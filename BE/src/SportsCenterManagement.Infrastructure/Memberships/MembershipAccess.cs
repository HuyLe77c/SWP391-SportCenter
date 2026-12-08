using System.Text.RegularExpressions;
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
        CancellationToken cancellationToken,
        DateTime? sessionStartAt = null)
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

        if (sessionStartAt is { } startAt && (startAt < membership.StartAt || startAt > membership.EndAt))
        {
            return Deny(Expired, "The membership expires before the session starts.");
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

    public static async Task<bool> CoversSportAsync(
        SportsCenterDbContext db,
        IReadOnlyCollection<BenefitDefinition> benefits,
        Guid sportId,
        CancellationToken cancellationToken)
    {
        var sportScopes = benefits
            .Where(benefit => string.Equals(
                benefit.Type,
                "SportAccess",
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (sportScopes.Count == 0)
        {
            return true;
        }

        var sport = await db.Activities
            .AsNoTracking()
            .Where(item => item.ActivityId == sportId)
            .Select(item => new { item.Code, item.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (sport is null)
        {
            return false;
        }

        return sportScopes.Any(scope =>
        {
            if (scope.IsUnlimited && string.IsNullOrWhiteSpace(scope.Description))
            {
                return true;
            }

            var text = scope.Description ?? string.Empty;
            return MatchesSport(text, sport.Code) || MatchesSport(text, sport.Name);
        });
    }

    private static bool MatchesSport(string description, string value)
        => !string.IsNullOrWhiteSpace(value) && Regex.IsMatch(description,
            @"(?<![\p{L}\p{N}_])" + Regex.Escape(value) + @"(?![\p{L}\p{N}_])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static MembershipAccess Deny(string errorCode, string detail)
        => new(null, errorCode, detail);
}
