namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class WorkoutPlanResponse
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
    public Guid CoachId { get; init; }

    /// <summary>The plan's exercise items as stored (JSON array), so the coach can reopen it.</summary>
    public string? ItemsJson { get; init; }

    /// <summary>The most recent member evaluation recorded for this plan (WORK-004).</summary>
    public WorkoutEvaluationResponse? LatestEvaluation { get; init; }
}
