using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Payments;

/// <summary>
/// PAY-001: the order is priced by the backend from the plan catalogue. The client never
/// sends an amount, a discount or a status.
/// </summary>
public sealed class OrderService(
    SportsCenterDbContext db,
    AuditWriter auditWriter,
    IdempotencyStore idempotency) : IOrderService
{
    private const string OrdersPath = "/api/v1/orders";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OrderResult> CreateAsync(
        CreateOrderRequest request,
        string? actorUserId,
        bool isStaff,
        string? ipAddress,
        string? idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(request, JsonOptions);
        var claim = await idempotency.ClaimAsync(
            actorUserId,
            OrdersPath,
            idempotencyKey,
            IdempotencyStore.Hash(payload),
            cancellationToken);

        switch (claim.Outcome)
        {
            case IdempotencyOutcome.Replay:
                var replayed = JsonSerializer.Deserialize<OrderResponse>(claim.ResultJson!, JsonOptions);
                return replayed is null
                    ? OrderResult.Failure(PaymentErrorCodes.ValidationError, "The stored idempotent result could not be read.")
                    : OrderResult.Success(replayed);
            case IdempotencyOutcome.Conflict:
                return OrderResult.Failure(
                    PaymentErrorCodes.IdempotencyKeyReused,
                    "The Idempotency-Key was already used with a different request.");
            case IdempotencyOutcome.InProgress:
                return OrderResult.Failure(
                    PaymentErrorCodes.IdempotencyInProgress,
                    "A request with this Idempotency-Key is still being processed.");
        }

        var orderType = string.IsNullOrWhiteSpace(request.OrderType) ? "Membership" : request.OrderType.Trim();
        if (orderType is not ("Membership" or "PTService"))
        {
            return await FailAsync(claim, PaymentErrorCodes.ValidationError, "OrderType must be Membership or PTService.", cancellationToken);
        }

        if (orderType == "PTService")
        {
            // The approved schema has no price catalogue for a standalone PT session, so the
            // backend has no trustworthy amount to charge. Sell PT inside a membership plan.
            return await FailAsync(
                claim,
                PaymentErrorCodes.OrderTypeUnsupported,
                "A standalone PT service has no price catalogue in the approved schema; sell it through a membership plan.",
                cancellationToken);
        }

        if (request.PlanId is not { } planId)
        {
            return await FailAsync(claim, PaymentErrorCodes.ValidationError, "PlanId is required for a membership order.", cancellationToken);
        }

        Member? member;
        if (request.MemberId is { } memberId)
        {
            if (!isStaff)
            {
                return await FailAsync(claim, PaymentErrorCodes.Forbidden, "Only staff can create an order for another member.", cancellationToken);
            }

            member = await db.Members.FirstOrDefaultAsync(item => item.MemberId == memberId, cancellationToken);
        }
        else
        {
            member = actorUserId is null
                ? null
                : await db.Members.FirstOrDefaultAsync(item => item.UserId == actorUserId, cancellationToken);
        }

        if (member is null)
        {
            return await FailAsync(claim, PaymentErrorCodes.MemberNotFound, "The member was not found.", cancellationToken);
        }

        if (member.Status != "Active")
        {
            return await FailAsync(
                claim,
                PaymentErrorCodes.MemberInactive,
                $"A member with status {member.Status} cannot place an order.",
                cancellationToken);
        }

        var plan = await db.Plans.AsNoTracking().FirstOrDefaultAsync(item => item.PlanId == planId, cancellationToken);
        if (plan is null)
        {
            return await FailAsync(claim, PaymentErrorCodes.PlanNotFound, "The plan was not found.", cancellationToken);
        }

        var now = DateTime.UtcNow;
        if (!plan.IsActive
            || (plan.EffectiveFrom is { } from && from > now)
            || (plan.EffectiveTo is { } to && to <= now))
        {
            return await FailAsync(claim, PaymentErrorCodes.PlanInactive, "The plan is not on sale at this time.", cancellationToken);
        }

        if (plan.Price <= 0)
        {
            return await FailAsync(
                claim,
                PaymentErrorCodes.PaymentAmountInvalid,
                "The plan price must be greater than zero.",
                cancellationToken);
        }

        var hasCurrentMembership = await db.Memberships.AnyAsync(
            item => item.MemberId == member.MemberId && (item.Status == "Active" || item.Status == "Suspended"),
            cancellationToken);
        if (hasCurrentMembership)
        {
            return await FailAsync(
                claim,
                PaymentErrorCodes.MembershipAlreadyActive,
                "The member already has a current membership. Use the renewal flow.",
                cancellationToken);
        }

        // No discount or tax rule exists in the approved schema, so both stay zero and the
        // total is the plan price. A future discount policy belongs in this service only.
        var order = new Order
        {
            OrderId = Guid.NewGuid(),
            OrderNumber = NewNumber("ORD"),
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            OrderType = "Membership",
            Subtotal = plan.Price,
            DiscountAmount = 0,
            TaxAmount = 0,
            Status = "PendingPayment",
            CreatedAt = now,
            CreatedBy = actorUserId,
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);

        var response = new OrderResponse
        {
            OrderId = order.OrderId,
            OrderNumber = order.OrderNumber,
            MemberId = order.MemberId,
            MemberName = member.FullName,
            PlanId = order.PlanId,
            PlanName = plan.Name,
            OrderType = order.OrderType,
            Subtotal = order.Subtotal,
            DiscountAmount = order.DiscountAmount,
            TaxAmount = order.TaxAmount,
            TotalAmount = order.Subtotal - order.DiscountAmount + order.TaxAmount,
            Status = order.Status,
            CreatedAt = order.CreatedAt,
        };

        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreateOrder",
            "Order",
            order.OrderId,
            "Order created for a membership plan.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response, JsonOptions),
            cancellationToken);

        await idempotency.CompleteAsync(claim, 201, JsonSerializer.Serialize(response, JsonOptions), cancellationToken);
        return OrderResult.Success(response);
    }

    public async Task<OrderResult> GetAsync(
        Guid orderId,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var order = await db.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.OrderId == orderId, cancellationToken);
        if (order is null)
        {
            return OrderResult.Failure(PaymentErrorCodes.OrderNotFound, "The order was not found.");
        }

        var member = await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MemberId == order.MemberId, cancellationToken);
        if (!isStaff && (actorUserId is null || member?.UserId != actorUserId))
        {
            return OrderResult.Failure(PaymentErrorCodes.Forbidden, "You can only read your own orders.");
        }

        string? planName = null;
        if (order.PlanId is { } planId)
        {
            planName = await db.Plans
                .AsNoTracking()
                .Where(item => item.PlanId == planId)
                .Select(item => item.Name)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var succeededPaymentId = await db.Payments
            .AsNoTracking()
            .Where(item => item.OrderId == order.OrderId && item.Status == "Succeeded")
            .Select(item => (Guid?)item.PaymentId)
            .FirstOrDefaultAsync(cancellationToken);

        return OrderResult.Success(new OrderResponse
        {
            OrderId = order.OrderId,
            OrderNumber = order.OrderNumber,
            MemberId = order.MemberId,
            MemberName = member?.FullName ?? string.Empty,
            PlanId = order.PlanId,
            PlanName = planName,
            OrderType = order.OrderType,
            Subtotal = order.Subtotal,
            DiscountAmount = order.DiscountAmount,
            TaxAmount = order.TaxAmount,
            TotalAmount = order.Subtotal - order.DiscountAmount + order.TaxAmount,
            Status = order.Status,
            SucceededPaymentId = succeededPaymentId,
            CreatedAt = order.CreatedAt,
        });
    }

    private async Task<OrderResult> FailAsync(
        IdempotencyClaim claim,
        string errorCode,
        string detail,
        CancellationToken cancellationToken)
    {
        await idempotency.ReleaseAsync(claim, cancellationToken);
        return OrderResult.Failure(errorCode, detail);
    }

    private static string NewNumber(string prefix)
        => $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant();
}
