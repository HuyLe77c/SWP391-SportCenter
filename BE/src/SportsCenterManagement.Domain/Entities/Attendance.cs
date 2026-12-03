namespace SportsCenterManagement.Domain.Entities;

public sealed class Attendance
{
    public Guid AttendanceId { get; set; }
    public Guid MemberId { get; set; }
    public Guid? BookingId { get; set; }
    public Guid? PTSessionId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? CheckInAt { get; set; }
    public DateTime? CheckOutAt { get; set; }
    public string RecordedBy { get; set; } = string.Empty;
    public DateTime RecordedAt { get; set; }
    public string? Notes { get; set; }
    public bool IsLocked { get; set; }
    public byte[] Version { get; set; } = [];
}
