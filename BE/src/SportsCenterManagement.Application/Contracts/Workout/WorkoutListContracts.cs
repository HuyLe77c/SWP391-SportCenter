namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class WorkoutPlanQuery
{
    public string? Search { get; init; }

    public Guid? MemberId { get; init; }

    public string? Status { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

public sealed class WorkoutPlanListItem
{
    public Guid WorkoutPlanId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Goal { get; init; }

    public DateOnly StartDate { get; init; }

    public DateOnly? EndDate { get; init; }

    public string Status { get; init; } = string.Empty;

    public bool VisibleToMember { get; init; }

    public string? Notes { get; init; }

    public DateTime CreatedAt { get; init; }

    public Guid MemberId { get; init; }

    public string MemberName { get; init; } = string.Empty;

    public Guid CoachId { get; init; }

    public int ItemCount { get; init; }

    public string? ItemsJson { get; init; }
}

public sealed class WorkoutPlanPageResponse
{
    public required IReadOnlyCollection<WorkoutPlanListItem> Items { get; init; }

    public required int Page { get; init; }

    public required int PageSize { get; init; }

    public required int TotalCount { get; init; }

    public required int TotalPages { get; init; }
}

public sealed class WorkoutResultQuery
{
    public Guid? MemberId { get; init; }

    public Guid? WorkoutPlanId { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

public sealed class WorkoutResultListItem
{
    public Guid WorkoutResultId { get; init; }

    public Guid MemberId { get; init; }

    public string MemberName { get; init; } = string.Empty;

    public Guid? CoachId { get; init; }

    public Guid? WorkoutPlanId { get; init; }

    public string? PlanName { get; init; }

    public Guid? WorkoutPlanItemId { get; init; }

    public DateTime PerformedAt { get; init; }

    public string? Status { get; init; }

    public int? ActualSets { get; init; }

    public int? ActualRepetitions { get; init; }

    public decimal? ActualWeight { get; init; }

    public int? ActualDurationSeconds { get; init; }

    public int? Rating { get; init; }

    public string? Notes { get; init; }

    public DateTime CreatedAt { get; init; }
}

public sealed class WorkoutResultPageResponse
{
    public required IReadOnlyCollection<WorkoutResultListItem> Items { get; init; }

    public required int Page { get; init; }

    public required int PageSize { get; init; }

    public required int TotalCount { get; init; }

    public required int TotalPages { get; init; }
}
