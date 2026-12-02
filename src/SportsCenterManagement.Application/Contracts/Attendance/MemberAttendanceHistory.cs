using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Attendance;

/// <summary>Filters for the signed-in member's own attendance history.</summary>
public sealed class MemberAttendanceQuery : IValidatableObject
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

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

        if (From is not null && To is not null && To < From)
        {
            yield return new ValidationResult("To must not be before From.", [nameof(To)]);
        }
    }
}

public sealed class MemberAttendanceResponse
{
    public Guid AttendanceId { get; init; }

    public Guid? SessionId { get; init; }

    public Guid? PTSessionId { get; init; }

    public string? BookingNumber { get; init; }

    public string Title { get; init; } = string.Empty;

    public string? Location { get; init; }

    public DateTime? StartAt { get; init; }

    public DateTime? EndAt { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTime? CheckInAt { get; init; }

    public DateTime? CheckOutAt { get; init; }

    public string? Notes { get; init; }

    public DateTime RecordedAt { get; init; }

    public bool IsLocked { get; init; }
}

public sealed class MemberAttendancePageResponse
{
    public IReadOnlyCollection<MemberAttendanceResponse> Items { get; init; } = [];

    public int Page { get; init; }

    public int PageSize { get; init; }

    public int TotalCount { get; init; }

    public int TotalPages { get; init; }
}
