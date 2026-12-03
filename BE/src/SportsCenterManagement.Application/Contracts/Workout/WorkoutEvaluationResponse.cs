namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class WorkoutEvaluationResponse
{
    public string? CompletionLevel { get; init; }
    public string? Progress { get; init; }
    public string? ImprovementAreas { get; init; }
    public string? NextGoal { get; init; }
    public string? Notes { get; init; }
    public DateTime? EvaluatedAt { get; init; }
    public string? EvaluatedBy { get; init; }
}
