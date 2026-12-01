using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Classes;

public sealed class ClassQuery : IValidatableObject
{
    private static readonly string[] AllowedStatuses = ["Draft", "Published", "Paused", "Archived"];
    private static readonly string[] AllowedSortFields = ["className", "classNumber", "createdAt"];
    private static readonly string[] AllowedDirections = ["asc", "desc"];

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Search { get; init; }
    public Guid? SportId { get; init; }
    public string? Status { get; init; }
    public string? Level { get; init; }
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
                "Status must be Draft, Published, Paused or Archived.",
                [nameof(Status)]);
        }

        if (SortBy is not null && !AllowedSortFields.Contains(SortBy, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "SortBy must be className, classNumber or createdAt.",
                [nameof(SortBy)]);
        }

        if (SortDirection is not null && !AllowedDirections.Contains(SortDirection, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult("SortDirection must be asc or desc.", [nameof(SortDirection)]);
        }
    }
}
