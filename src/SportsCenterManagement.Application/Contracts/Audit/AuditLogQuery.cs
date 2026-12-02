using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Audit;

/// <summary>
/// Filters for the audit log of Chapter 22.6. Results are always newest first; the caller cannot
/// choose a sort order because an audit trail is read chronologically.
/// </summary>
public sealed class AuditLogQuery : IValidatableObject
{
    /// <summary>Entity name written by the service, for example <c>Member</c> or <c>Payment</c>.</summary>
    public string? RecordType { get; init; }

    public Guid? RecordId { get; init; }

    /// <summary>Action name, for example <c>LockUser</c> or <c>ConfirmPayment</c>.</summary>
    public string? Action { get; init; }

    /// <summary>The account that performed the change.</summary>
    public string? ActorUserId { get; init; }

    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }

    /// <summary>Action, record type or reason.</summary>
    public string? Search { get; init; }

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Page < 1)
        {
            yield return new ValidationResult("Page must be at least 1.", [nameof(Page)]);
        }

        if (PageSize is < 1 or > 100)
        {
            yield return new ValidationResult("PageSize must be between 1 and 100.", [nameof(PageSize)]);
        }

        if (From is not null && To is not null && To <= From)
        {
            yield return new ValidationResult("To must be after From.", [nameof(To)]);
        }
    }
}
