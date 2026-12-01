namespace SportsCenterManagement.Domain.Entities;

public sealed class PTSession
{
    public Guid PTSessionId { get; set; }
    public string PTNumber { get; set; } = string.Empty;
    public Guid MemberId { get; set; }
    public Guid CoachId { get; set; }
    public Guid MembershipId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Status { get; set; } = "Confirmed";
    public DateTime BookedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }
    public string? Location { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] Version { get; set; } = [];
}
