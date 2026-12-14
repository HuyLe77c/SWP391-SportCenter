using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Payments.SePay;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Memberships;

public sealed class MembershipPurchaseService(
    SportsCenterDbContext db,
    IOrderService orders,
    IPaymentService payments,
    AuditWriter auditWriter,
    IOptions<SePayOptions>? sepay = null) : IMembershipPurchaseService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<PaymentResult> StartAsync(StartMembershipPurchaseRequest request,string? userId,string? key,string? ipAddress,CancellationToken cancellationToken=default)
    {
        if (string.Equals(request.PaymentMethod, "BankTransfer", StringComparison.OrdinalIgnoreCase) && sepay?.Value.Enabled != true)
            return PaymentResult.Failure(PaymentErrorCodes.ProviderUnavailable, "SePay is not enabled for this centre.");
        await using var mutation=await SchedulingMutationLock.AcquireAsync(db,cancellationToken);
        await using var transaction=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(cancellationToken):null;
        var innerKey=string.IsNullOrWhiteSpace(key)?null:IdempotencyStore.Hash("membership-purchase:"+key);
        var order=await orders.CreateAsync(new CreateOrderRequest{PlanId=request.PlanId,OrderType="Membership"},userId,false,ipAddress,innerKey,cancellationToken);
        if(!order.Succeeded)return PaymentResult.Failure(order.ErrorCode!,order.Detail!);
        var payment=await payments.CreateAsync(new CreatePaymentRequest{OrderId=order.Order!.OrderId,Method=request.PaymentMethod},userId,false,ipAddress,innerKey,cancellationToken);
        if(!payment.Succeeded)return payment;
        if(transaction is not null)await transaction.CommitAsync(cancellationToken);
        return payment;
    }

    public async Task<PaymentResult> StartRenewalAsync(
        Guid membershipId,
        StartMembershipRenewalRequest request,
        string? userId,
        bool isStaff,
        string? key,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(request.PaymentMethod, "BankTransfer", StringComparison.OrdinalIgnoreCase) && sepay?.Value.Enabled != true)
        {
            return PaymentResult.Failure(PaymentErrorCodes.ProviderUnavailable, "SePay is not enabled for this centre.");
        }

        await using var mutation = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var current = await db.Memberships
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.MembershipId == membershipId, cancellationToken);
        if (current is null)
        {
            return PaymentResult.Failure(MembershipErrorCodes.MembershipNotFound, "The membership was not found.");
        }

        var member = await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.MemberId == current.MemberId, cancellationToken);
        if (member is null)
        {
            return PaymentResult.Failure(PaymentErrorCodes.MemberNotFound, "The member was not found.");
        }

        if (!isStaff && !string.Equals(member.UserId, userId, StringComparison.Ordinal))
        {
            return PaymentResult.Failure(PaymentErrorCodes.Forbidden, "You can only renew your own membership.");
        }

        if (member.Status != "Active")
        {
            return PaymentResult.Failure(
                PaymentErrorCodes.MemberInactive,
                $"A member with status {member.Status} cannot renew a membership.");
        }

        if (await db.Memberships.AnyAsync(
                x => x.RenewedFromId == membershipId && (x.Status == "Scheduled" || x.Status == "Active" || x.Status == "Suspended"),
                cancellationToken))
        {
            return PaymentResult.Failure(
                PaymentErrorCodes.MembershipAlreadyActive,
                "This membership already has a current or scheduled renewal. Renew the latest membership instead.");
        }

        var targetPlanId = request.PlanId is { } requestedPlanId && requestedPlanId != Guid.Empty
            ? requestedPlanId
            : current.PlanId;

        var plan = await db.Plans
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.PlanId == targetPlanId, cancellationToken);
        if (plan is null)
        {
            return PaymentResult.Failure(PaymentErrorCodes.PlanNotFound, "The plan was not found.");
        }

        var now = DateTime.UtcNow;
        if (!plan.IsActive
            || (plan.EffectiveFrom is { } from && from > now)
            || (plan.EffectiveTo is { } to && to <= now))
        {
            return PaymentResult.Failure(PaymentErrorCodes.PlanInactive, "The plan is not on sale at this time.");
        }

        if (plan.Price < 0)
        {
            return PaymentResult.Failure(PaymentErrorCodes.PaymentAmountInvalid, "The plan price must not be negative.");
        }

        var upgrade = request.UpgradePrice.HasValue;
        if (upgrade != MembershipUpgrade.RequiresConfirmation(current, plan) ||
            (upgrade && request.UpgradePrice != plan.Price))
            return PaymentResult.Failure("UPGRADE_CONFIRMATION_REQUIRED", "Confirm the upgrade at the full current price.");
        if (upgrade)
        {
            var reason = await MembershipUpgrade.PrepareAsync(db, current, plan.PlanId, plan.Price,
                plan.BenefitsJson, now, MembershipService.CalculateEndAt(now, plan.DurationValue, plan.DurationUnit),
                cancellationToken);
            if (reason is not null)
                return PaymentResult.Failure("UPGRADE_UNAVAILABLE", reason);
        }

        var order = new Order
        {
            OrderId = Guid.NewGuid(),
            OrderNumber = $"ORD-{now:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant(),
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            OrderType = "Membership",
            Subtotal = plan.Price,
            DiscountAmount = 0,
            TaxAmount = 0,
            Status = "PendingPayment",
            CreatedAt = now,
            CreatedBy = userId,
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);

        await auditWriter.TryWriteAsync(
            userId,
            "CreateRenewalOrder",
            "Order",
            order.OrderId,
            $"Online renewal order created from membership {current.MembershipNumber}.",
            ipAddress,
            null,
            JsonSerializer.Serialize(new { order.OrderId, order.OrderNumber, order.MemberId, order.PlanId, RenewedFromMembershipId = current.MembershipId, TotalAmount = plan.Price }, JsonOptions),
            cancellationToken);

        var innerKey = string.IsNullOrWhiteSpace(key) ? null : IdempotencyStore.Hash("membership-renewal:" + key);
        var payment = await payments.CreateAsync(
            new CreatePaymentRequest
            {
                OrderId = order.OrderId,
                Method = request.PaymentMethod,
                RenewedFromMembershipId = current.MembershipId,
                IsUpgrade = upgrade,
            },
            userId,
            isStaff,
            ipAddress,
            innerKey,
            cancellationToken);

        if (!payment.Succeeded)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            return payment;
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return payment;
    }
}
