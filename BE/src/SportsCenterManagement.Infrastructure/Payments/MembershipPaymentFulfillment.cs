using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Payments;

public sealed record MembershipFulfillmentResult(Membership? Membership, string? ErrorCode = null, string? Detail = null);

public static class MembershipPaymentFulfillment
{
    public static async Task<MembershipFulfillmentResult> StageAsync(SportsCenterDbContext db, Order order, Payment payment,
        DateTime activationUtc, string? actorUserId, CancellationToken cancellationToken)
    {
        if (order.OrderType != "Membership") return new(null);
        if (await db.Memberships.AnyAsync(x => x.PaymentId == payment.PaymentId, cancellationToken)) return new(null);
        if (await db.Memberships.AnyAsync(x => x.MemberId == order.MemberId && (x.Status == "Active" || x.Status == "Suspended"), cancellationToken))
            return new(null, PaymentErrorCodes.MembershipAlreadyActive, "The member already has a current membership.");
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
        var member = new Membership
        {
            MembershipId = Guid.NewGuid(), MembershipNumber = "MBR-" + RandomNumberGenerator.GetHexString(20),
            MemberId = order.MemberId, PlanId = snapshot.PlanId, PaymentId = payment.PaymentId,
            PlanNameAtPurchase = snapshot.Name, PriceAtPurchase = payment.Amount, BenefitsAtPurchaseJson = snapshot.BenefitsJson,
            StartAt = activationUtc, EndAt = snapshot.DurationUnit switch { "Month" => activationUtc.AddMonths(snapshot.DurationValue), "Year" => activationUtc.AddYears(snapshot.DurationValue), _ => activationUtc.AddDays(snapshot.DurationValue) },
            Status = "Active", CreatedAt = activationUtc, CreatedBy = actorUserId,
        };
        return new(member);
    }
}
