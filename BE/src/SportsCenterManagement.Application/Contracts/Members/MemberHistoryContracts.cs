namespace SportsCenterManagement.Application.Contracts.Members;

/// <summary>Section 6.7: the eight groups of a member history, paged one group at a time.</summary>
public static class MemberHistoryGroups
{
    public const string Memberships = "memberships";
    public const string Payments = "payments";
    public const string Bookings = "bookings";
    public const string PtSessions = "pt-sessions";
    public const string Attendances = "attendances";
    public const string WorkoutPlans = "workout-plans";
    public const string WorkoutResults = "workout-results";
    public const string SupportRequests = "support-requests";

    public static readonly string[] All =
    [
        Memberships,
        Payments,
        Bookings,
        PtSessions,
        Attendances,
        WorkoutPlans,
        WorkoutResults,
        SupportRequests,
    ];
}

public sealed class MemberHistoryQuery
{
    public string? Group { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

public sealed class MemberHistoryItem
{
    public required string Type { get; init; }
    public required Guid Id { get; init; }
    public required DateTime OccurredAt { get; init; }
    public required string Title { get; init; }
    public string? Status { get; init; }
    public decimal? Amount { get; init; }
}

public sealed class MemberHistoryResponse
{
    public required string Group { get; init; }
    public required IReadOnlyCollection<MemberHistoryItem> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }
    public required int TotalPages { get; init; }
}

public sealed class MemberHistoryResult
{
    private MemberHistoryResult(MemberHistoryResponse? response, string? errorCode, string? detail)
    {
        Response = response;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Response is not null;
    public MemberHistoryResponse? Response { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static MemberHistoryResult Success(MemberHistoryResponse response) => new(response, null, null);

    public static MemberHistoryResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
