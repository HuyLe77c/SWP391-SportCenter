namespace SportsCenterManagement.Application.Contracts.Coaches;

public static class CoachErrorCodes
{
    public const string NotFound = "COACH_NOT_FOUND";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
}

public sealed class CoachQuery
{
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed class CoachResponse
{
    public required Guid CoachId { get; init; }
    public required string FullName { get; init; }
    public string? Specialization { get; init; }
    public string? Biography { get; init; }
    public int? YearsOfExperience { get; init; }
    public string? Certification { get; init; }
    public required bool IsPublic { get; init; }
}

public sealed class CoachPageResponse
{
    public required IReadOnlyCollection<CoachResponse> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }
    public required int TotalPages { get; init; }
}

/// <summary>An interval the coach already works, so the caller can subtract it from opening hours.</summary>
public sealed class CoachBusyInterval
{
    public required string Kind { get; init; }
    public required Guid ReferenceId { get; init; }
    public required DateTime StartAt { get; init; }
    public required DateTime EndAt { get; init; }
}

public sealed class CoachAvailabilityResponse
{
    public required Guid CoachId { get; init; }
    public required DateTime From { get; init; }
    public required DateTime To { get; init; }
    public required IReadOnlyCollection<CoachBusyInterval> Busy { get; init; }
}

public sealed class CoachScheduleItem
{
    public required string Kind { get; init; }
    public required Guid ReferenceId { get; init; }
    public required string Title { get; init; }
    public required string Status { get; init; }
    public required DateTime StartAt { get; init; }
    public required DateTime EndAt { get; init; }
    public string? Location { get; init; }
}

public sealed class CoachScheduleResponse
{
    public required Guid CoachId { get; init; }
    public required DateTime From { get; init; }
    public required DateTime To { get; init; }
    public required IReadOnlyCollection<CoachScheduleItem> Items { get; init; }
}

public sealed class CoachAvailabilityResult
{
    private CoachAvailabilityResult(CoachAvailabilityResponse? availability, string? errorCode, string? detail)
    {
        Availability = availability;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Availability is not null;
    public CoachAvailabilityResponse? Availability { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static CoachAvailabilityResult Success(CoachAvailabilityResponse availability)
        => new(availability, null, null);

    public static CoachAvailabilityResult Failure(string errorCode, string detail)
        => new(null, errorCode, detail);
}

public sealed class CoachScheduleResult
{
    private CoachScheduleResult(CoachScheduleResponse? schedule, string? errorCode, string? detail)
    {
        Schedule = schedule;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Schedule is not null;
    public CoachScheduleResponse? Schedule { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static CoachScheduleResult Success(CoachScheduleResponse schedule)
        => new(schedule, null, null);

    public static CoachScheduleResult Failure(string errorCode, string detail)
        => new(null, errorCode, detail);
}
