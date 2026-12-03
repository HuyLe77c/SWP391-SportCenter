namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class WorkoutResultResponse
{
    public Guid WorkoutResultId { get; init; }
    public Guid MemberId { get; init; }
    public Guid? WorkoutPlanId { get; init; }
    public Guid? WorkoutPlanItemId { get; init; }
    public string? ExerciseId { get; init; }
    public Guid? PTSessionId { get; init; }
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