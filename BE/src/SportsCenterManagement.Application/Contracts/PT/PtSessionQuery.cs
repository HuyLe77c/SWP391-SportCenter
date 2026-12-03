using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class PtSessionQuery : IValidatableObject
{
    private static readonly string[] AllowedStatuses =
        ["Confirmed", "Cancelled", "InProgress", "Completed", "NoShow"];

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Status { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }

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

        if (Status is not null && !AllowedStatuses.Contains(Status, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "Status must be Confirmed, Cancelled, InProgress, Completed or NoShow.",
                [nameof(Status)]);
        }

        if (From is not null && To is not null && To <= From)
        {
            yield return new ValidationResult("To must be after From.", [nameof(To)]);
        }
    }
}
