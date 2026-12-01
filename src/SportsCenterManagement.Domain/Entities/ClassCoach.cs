namespace SportsCenterManagement.Domain.Entities;

public sealed class ClassCoach
{
    public Guid ClassCoachId { get; set; }
    public Guid SessionId { get; set; }
    public Guid CoachId { get; set; }
    public DateTime AssignedAt { get; set; }
    public string? AssignedBy { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? EndReason { get; set; }
}
