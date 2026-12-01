using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Plans;

namespace SportsCenterManagement.Infrastructure.Memberships;

/// <summary>
/// One place that decides whether a membership may be used right now, so class booking
/// and PT scheduling cannot drift apart. The benefit shape itself is read from the
/// snapshot taken at purchase time.
/// </summary>
internal sealed record MembershipAccess(Membership? Membership, string? ErrorCode, string? Detail)
{
    public const string NotFound = "MEMBERSHIP_NOT_FOUND";
    public const string Expired = "MEMBERSHIP_EXPIRED";
    public const string Suspended = "MEMBERSHIP_SUSPENDED";
    public const string Cancelled = "MEMBERSHIP_CANCELLED";

    public static async Task<MembershipAccess> ResolveAsync(
        SportsCenterDbContext db,
        Guid memberId,
        Guid? requestedMembershipId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        Membership? membership;

        if (requestedMembershipId is { } membershipId)
        {
            membership = await db.Memberships
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.MembershipId == membershipId && item.MemberId == memberId,
                    cancellationToken);

            if (membership is null)
            {
                return Deny(NotFound, "The membership was not found for this member.");
            }
        }
        else
        {
            membership = await db.Memberships
                .AsNoTracking()
                .Where(item => item.MemberId == memberId
                    && (item.Status == "Active" || item.Status == "Suspended"))
                .OrderByDescending(item => item.EndAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (membership is null)
            {
                return Deny(NotFound, "The member has no membership to use.");
            }
        }

        if (membership.Status == "Suspended")
        {
            return Deny(Suspended, "The membership is suspended.");
        }

        if (membership.Status == "Cancelled")
        {
            return Deny(Cancelled, "The membership was cancelled.");
        }

        if (membership.Status != "Active" || now < membership.StartAt || now > membership.EndAt)
        {
            return Deny(Expired, "The membership is not valid at this time.");
        }

        return new MembershipAccess(membership, null, null);
    }

    public static IReadOnlyCollection<BenefitDefinition> Benefits(Membership membership)
        => PlanService.ParseBenefits(membership.BenefitsAtPurchaseJson);

    public static BenefitDefinition? FindBenefit(
        IEnumerable<BenefitDefinition> benefits,
        string type)
        => benefits.FirstOrDefault(benefit =>
            string.Equals(benefit.Type, type, StringComparison.OrdinalIgnoreCase));

    private static MembershipAccess Deny(string errorCode, string detail)
        => new(null, errorCode, detail);
}
