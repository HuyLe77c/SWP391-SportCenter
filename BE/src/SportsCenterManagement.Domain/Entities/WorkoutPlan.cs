namespace SportsCenterManagement.Domain.Entities;

public sealed class WorkoutPlan
{
    public Guid WorkoutPlanId { get; set; }
    public Guid MemberId { get; set; }
    public Guid CoachId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Goal { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Status { get; set; } = "Draft";
    public string ExercisesAndResultsJson { get; set; } = string.Empty;
    public bool VisibleToMember { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public byte[] Version { get; set; } = [];
}
