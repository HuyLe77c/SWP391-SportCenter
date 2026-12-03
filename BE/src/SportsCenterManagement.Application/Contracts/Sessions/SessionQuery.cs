using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Sessions;

public sealed class SessionQuery : IValidatableObject
{
    private static readonly string[] AllowedStatuses =
        ["Scheduled", "Open", "Full", "InProgress", "Completed", "Cancelled"];

    private static readonly string[] AllowedSortFields = ["startAt", "createdAt"];
    private static readonly string[] AllowedDirections = ["asc", "desc"];

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public Guid? ClassId { get; init; }
    public Guid? SportId { get; init; }
    public Guid? CoachId { get; init; }
    public string? Status { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    public string? SortBy { get; init; }
    public string? SortDirection { get; init; }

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
                "Status must be Scheduled, Open, Full, InProgress, Completed or Cancelled.",
                [nameof(Status)]);
        }

        if (From is not null && To is not null && To <= From)
        {
            yield return new ValidationResult("To must be after From.", [nameof(To)]);
        }

        if (SortBy is not null && !AllowedSortFields.Contains(SortBy, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "SortBy must be startAt or createdAt.",
                [nameof(SortBy)]);
        }

        if (SortDirection is not null && !AllowedDirections.Contains(SortDirection, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult("SortDirection must be asc or desc.", [nameof(SortDirection)]);
        }
    }
}
