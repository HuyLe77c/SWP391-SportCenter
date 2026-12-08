namespace SportsCenterManagement.Domain.Entities;

public sealed class ClassSession
{
    public Guid SessionId { get; set; }
    public Guid ClassId { get; set; }
    public Guid? RoomId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public int Capacity { get; set; }
    public string? Location { get; set; }
    public string Status { get; set; } = "Scheduled";
    public string? Notes { get; set; }
    public DateTime? AttendanceLockedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public byte[] Version { get; set; } = [];
}
