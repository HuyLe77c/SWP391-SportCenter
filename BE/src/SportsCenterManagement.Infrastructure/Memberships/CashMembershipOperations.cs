using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Memberships;

/// <summary>Atomic public cash operations. MembershipService supplies the internal business steps.</summary>
public sealed class CashMembershipOperations(SportsCenterDbContext db, IMembershipService memberships) : ICashMembershipOperations
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<MembershipResult> PurchaseAsync(Guid memberId, PurchaseMembershipRequest request, string? actorUserId,
        string? ipAddress, string? idempotencyKey, CancellationToken cancellationToken = default)
        => ExecuteAsync($"/api/v1/members/{memberId:D}/memberships", request.PlanId, request.ReceivedAmount,
            request.ReceivedByEmployeeId, actorUserId, idempotencyKey,
            () => memberships.PurchaseAsync(memberId, request, actorUserId, ipAddress, cancellationToken), cancellationToken);

    public Task<MembershipResult> RenewAsync(Guid membershipId, RenewMembershipRequest request, string? actorUserId,
        string? ipAddress, string? idempotencyKey, CancellationToken cancellationToken = default)
        => ExecuteAsync($"/api/v1/memberships/{membershipId:D}/renew", request.PlanId, request.ReceivedAmount,
            request.ReceivedByEmployeeId, actorUserId, idempotencyKey,
            () => memberships.RenewAsync(membershipId, request, actorUserId, ipAddress, cancellationToken), cancellationToken, request.UpgradePrice);

    private async Task<MembershipResult> ExecuteAsync(string path, Guid planId, decimal? amount, Guid? receiverId,
        string? actorUserId, string? key, Func<Task<MembershipResult>> operation, CancellationToken cancellationToken, decimal? upgradePrice = null)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
            return MembershipResult.Failure(MembershipErrorCodes.Forbidden, "An authenticated cashier is required.");
        if (string.IsNullOrWhiteSpace(key) || key.Length > 100 || key.Any(char.IsControl))
            return MembershipResult.Failure(MembershipErrorCodes.IdempotencyKeyRequired, "Supply an Idempotency-Key of 1 to 100 characters.");
        if (amount is null or < 0 or > 9999999999999999.99m || decimal.Round(amount.Value, 2) != amount)
            return MembershipResult.Failure(MembershipErrorCodes.ValidationError, "receivedAmount is required and must be a nonnegative VND amount with at most two decimal places.");

        await using var mutation = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        // A serializable read holds the selected plan price stable until commit, even against direct price edits.
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken) : null;
        var receiver = await CashReceiver.ResolveAsync(db, receiverId, actorUserId, cancellationToken);
        if (receiver.Forbidden)
            return MembershipResult.Failure(MembershipErrorCodes.Forbidden, "You cannot receive cash as another employee.");
        if (receiver.Employee is null)
            return MembershipResult.Failure(MembershipErrorCodes.ReceiverRequired, "The signed-in cashier must have an active employee profile.");

        var normalizedKey = key.Trim();
        var hash = IdempotencyStore.Hash(JsonSerializer.Serialize(new
        {
            PlanId = planId, ReceivedAmount = amount.Value.ToString("0.##", CultureInfo.InvariantCulture),
            ReceivedByEmployeeId = receiverId,
        }, JsonOptions));
        if (upgradePrice.HasValue)
            hash = IdempotencyStore.Hash(hash + ":upgrade:" + upgradePrice.Value.ToString(CultureInfo.InvariantCulture));
        var existing = await db.RequestKeys.SingleOrDefaultAsync(x => x.UserId == actorUserId && x.ApiPath == path
            && x.RequestKey == normalizedKey, cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestHash != hash)
                return MembershipResult.Failure(MembershipErrorCodes.IdempotencyKeyReused, "This key belongs to a different request.");
            if (existing.Status != "Completed" || string.IsNullOrWhiteSpace(existing.ResultJson))
                return MembershipResult.Failure(MembershipErrorCodes.IdempotencyInProgress, "The operation is still processing.");
            // These financial keys are never reclaimed automatically, even after ExpiresAt.
            var original = JsonSerializer.Deserialize<MembershipResponse>(existing.ResultJson, JsonOptions);
            return original is null
                ? MembershipResult.Failure(MembershipErrorCodes.ConcurrencyConflict, "The stored operation result is unavailable.")
                : MembershipResult.Success(original);
        }

        var plan = await db.Plans.SingleOrDefaultAsync(x => x.PlanId == planId, cancellationToken);
        if (plan is null) return MembershipResult.Failure(MembershipErrorCodes.PlanNotFound, "The plan was not found.");
        if (plan.Price != amount)
            return MembershipResult.Failure(MembershipErrorCodes.AmountMismatch, $"receivedAmount must equal the current plan price of {plan.Price} VND. No cash transaction was recorded.");
        try
        {
            var result = await operation();
            if (!result.Succeeded)
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                db.ChangeTracker.Clear();
                return result;
            }
            var now = DateTime.UtcNow;
            db.RequestKeys.Add(new RequestKeyRecord
            {
                RequestId = Guid.NewGuid(), UserId = actorUserId, ApiPath = path, RequestKey = normalizedKey,
                RequestHash = hash, Status = "Completed", ResultCode = 201,
                ResultJson = JsonSerializer.Serialize(result.Membership, JsonOptions), CreatedAt = now, ExpiresAt = now.AddHours(24),
            });
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateException)
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return MembershipResult.Failure(MembershipErrorCodes.ConcurrencyConflict, "The cash operation could not commit. Retry with the same Idempotency-Key.");
        }
    }
}
