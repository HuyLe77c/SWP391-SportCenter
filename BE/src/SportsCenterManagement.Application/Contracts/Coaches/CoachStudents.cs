namespace SportsCenterManagement.Application.Contracts.Coaches;

/// <summary>A member the signed-in coach actually trains, derived from their sessions and PT bookings.</summary>
public sealed class CoachStudentResponse
{
    public Guid MemberId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string PhoneNumber { get; init; } = string.Empty;

    public string? Email { get; init; }

    public string Status { get; init; } = string.Empty;

    public int SessionCount { get; init; }

    public int AttendedCount { get; init; }

    public DateTime? LastSessionAt { get; init; }

    public int ActivePlanCount { get; init; }
}

public sealed class CoachStudentPageResponse
{
    public required IReadOnlyCollection<CoachStudentResponse> Items { get; init; }

    public required int Page { get; init; }

    public required int PageSize { get; init; }

    public required int TotalCount { get; init; }

    public required int TotalPages { get; init; }
}
