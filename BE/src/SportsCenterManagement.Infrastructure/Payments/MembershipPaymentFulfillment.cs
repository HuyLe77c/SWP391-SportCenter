using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Memberships;

namespace SportsCenterManagement.Infrastructure.Payments;

public sealed record MembershipFulfillmentResult(Membership? Membership, string? ErrorCode = null, string? Detail = null);

public static class MembershipPaymentFulfillment
{
    public static async Task<MembershipFulfillmentResult> StageAsync(SportsCenterDbContext db, Order order, Payment payment,
        DateTime activationUtc, string? actorUserId, CancellationToken cancellationToken)
    {
        if (order.OrderType != "Membership") return new(null);
        if (await db.Memberships.AnyAsync(x => x.PaymentId == payment.PaymentId, cancellationToken)) return new(null);
        MembershipFulfillmentSnapshot? snapshot;
        if (payment.Method == "BankTransfer")
        {
            try { snapshot = JsonSerializer.Deserialize<MembershipFulfillmentSnapshot>(payment.FulfillmentSnapshotJson ?? ""); }
            catch (JsonException) { return new(null, PaymentErrorCodes.ValidationError, "The checkout fulfillment snapshot is invalid."); }
        }
        else
        {
            var plan = await db.Plans.AsNoTracking().FirstOrDefaultAsync(x => x.PlanId == order.PlanId, cancellationToken);
            snapshot = plan is null ? null : new(plan.PlanId, plan.Name, plan.DurationValue, plan.DurationUnit, plan.BenefitsJson, payment.Amount);
        }
        if (snapshot is null || snapshot.PlanId != order.PlanId || snapshot.Amount != payment.Amount || snapshot.DurationValue <= 0
            || snapshot.DurationUnit is not ("Day" or "Month" or "Year") || string.IsNullOrWhiteSpace(snapshot.Name))
            return new(null, PaymentErrorCodes.ValidationError, "The membership fulfillment data is invalid.");
        try
        {
            using var benefits = JsonDocument.Parse(snapshot.BenefitsJson);
            if (benefits.RootElement.ValueKind != JsonValueKind.Array) return new(null, PaymentErrorCodes.ValidationError, "The benefits snapshot is invalid.");
        }
        catch (JsonException) { return new(null, PaymentErrorCodes.ValidationError, "The benefits snapshot is invalid."); }

        DateTime startAt;
        DateTime endAt;
        string status;
        Guid? renewedFromId = snapshot.RenewedFromMembershipId;

        Membership? upgradeSource = null;
        if (renewedFromId is { } sourceId)
        {
            var current = await db.Memberships.FirstOrDefaultAsync(
                x => x.MembershipId == sourceId && x.MemberId == order.MemberId,
                cancellationToken);
            if (current is null)
                return new(null, PaymentErrorCodes.OrderNotFound, "The membership being renewed was not found.");

            if (await db.Memberships.AnyAsync(
                    x => x.RenewedFromId == sourceId && (x.Status == "Scheduled" || x.Status == "Active" || x.Status == "Suspended"),
                    cancellationToken))
                return new(null, PaymentErrorCodes.MembershipAlreadyActive, "This membership already has a current or scheduled renewal.");

            if (snapshot.IsUpgrade)
            {
                upgradeSource = current;
                startAt = activationUtc;
                status = "Active";
            }
            else
            {
                // Start after the latest membership that still counts. This keeps a
                // single Active row per member when an older Expired plan is renewed
                // while a newer Active/Scheduled plan exists.
                var latestEnd = await db.Memberships
                    .AsNoTracking()
                    .Where(x => x.MemberId == order.MemberId
                        && (x.Status == "Active" || x.Status == "Suspended" || x.Status == "Scheduled" || x.MembershipId == sourceId))
                    .MaxAsync(x => (DateTime?)x.EndAt, cancellationToken);
                startAt = latestEnd is { } end && end > activationUtc ? end : activationUtc;
                status = startAt > activationUtc ? "Scheduled" : "Active";
            }
            endAt = CalculateEndAt(startAt, snapshot.DurationValue, snapshot.DurationUnit);
        }
        else
        {
            if (await db.Memberships.AnyAsync(x => x.MemberId == order.MemberId && (x.Status == "Active" || x.Status == "Suspended"), cancellationToken))
                return new(null, PaymentErrorCodes.MembershipAlreadyActive, "The member already has a current membership.");

            startAt = activationUtc;
            status = "Active";
            endAt = CalculateEndAt(startAt, snapshot.DurationValue, snapshot.DurationUnit);
        }

        var member = new Membership
        {
            MembershipId = Guid.NewGuid(), MembershipNumber = "MBR-" + RandomNumberGenerator.GetHexString(20),
            MemberId = order.MemberId, PlanId = snapshot.PlanId, PaymentId = payment.PaymentId,
            RenewedFromId = renewedFromId,
            PlanNameAtPurchase = snapshot.Name, PriceAtPurchase = payment.Amount, BenefitsAtPurchaseJson = snapshot.BenefitsJson,
            StartAt = startAt, EndAt = endAt,
            Status = status, CreatedAt = activationUtc, CreatedBy = actorUserId,
        };
        if (upgradeSource is not null)
        {
            var reason = await MembershipUpgrade.PrepareAsync(db, upgradeSource, snapshot.PlanId,
                snapshot.Amount, snapshot.BenefitsJson, activationUtc, endAt, cancellationToken, member);
            if (reason is not null) return new(null, "UPGRADE_UNAVAILABLE", reason);
        }
        return new(member);
    }

    private static DateTime CalculateEndAt(DateTime startAt, int durationValue, string durationUnit) => durationUnit switch
    {
        "Month" => startAt.AddMonths(durationValue),
        "Year" => startAt.AddYears(durationValue),
        _ => startAt.AddDays(durationValue),
    };
}
