namespace SportsCenterManagement.Domain.Entities;

public sealed class WorkoutResult
{
    public Guid WorkoutResultId { get; set; }
    public Guid MemberId { get; set; }
    public Guid? WorkoutPlanId { get; set; }
    public Guid? WorkoutPlanItemId { get; set; }
    public Guid? PTSessionId { get; set; }
    public DateTime PerformedAt { get; set; }
    public string? Status { get; set; }
    public int? ActualSets { get; set; }
    public int? ActualRepetitions { get; set; }
    public decimal? ActualWeight { get; set; }
    public int? ActualDurationSeconds { get; set; }
    public int? Rating { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public byte[] Version { get; set; } = [];
}