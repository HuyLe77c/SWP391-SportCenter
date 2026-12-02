using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Credits;

/// <summary>
/// One place that writes the append-only credit ledger of 19.8, so PT completion and the
/// upcoming no-show flow cannot invent their own shape. The unique filtered index
/// UX_Credit_OneEffect makes a second Consume for the same source impossible.
/// </summary>
internal static class CreditLedger
{
    public const string ClassCredit = "Class";
    public const string PtCredit = "PT";

    public const string PTSessionSource = "PTSession";
    public const string Consume = "Consume";

    public static CreditChange Consumed(
        Guid membershipId,
        Guid memberId,
        string creditType,
        string sourceType,
        Guid sourceId,
        string reason,
        DateTime now,
        string? createdBy)
        => new()
        {
            CreditChangeId = Guid.NewGuid(),
            MembershipId = membershipId,
            MemberId = memberId,
            CreditType = creditType,
            SourceType = sourceType,
            SourceId = sourceId,
            ChangeType = Consume,
            Credits = 1,
            Reason = reason,
            CreatedAt = now,
            CreatedBy = createdBy,
        };
}
