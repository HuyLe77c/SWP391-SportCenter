using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Members;

public sealed class MemberQuery : IValidatableObject
{
    private static readonly string[] AllowedStatuses = ["Active", "Inactive", "Blocked"];
    private static readonly string[] AllowedSortFields = ["createdAt", "fullName", "memberNumber"];
    private static readonly string[] AllowedDirections = ["asc", "desc"];

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Search { get; init; }
    public string? Status { get; init; }
    public string? SortBy { get; init; }
    public string? SortDirection { get; init; }
    public DateTimeOffset? CreatedFrom { get; init; }
    public DateTimeOffset? CreatedTo { get; init; }
    public bool? HasCurrentMembership { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CreatedFrom is { } from && CreatedTo is { } to && from >= to)
        {
            yield return new ValidationResult("CreatedTo must be later than CreatedFrom.", [nameof(CreatedTo)]);
        }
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
                "Status must be Active, Inactive or Blocked.",
                [nameof(Status)]);
        }

        if (SortBy is not null && !AllowedSortFields.Contains(SortBy, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "SortBy must be createdAt, fullName or memberNumber.",
                [nameof(SortBy)]);
        }

        if (SortDirection is not null && !AllowedDirections.Contains(SortDirection, StringComparer.OrdinalIgnoreCase))
        {
            yield return new ValidationResult("SortDirection must be asc or desc.", [nameof(SortDirection)]);
        }
    }
}
