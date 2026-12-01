namespace SportsCenterManagement.Application.Contracts.Attendance;

public sealed class UpdateAttendanceRequest
{
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset? CheckInAt { get; init; }
    public DateTimeOffset? CheckOutAt { get; init; }
    public string? Notes { get; init; }

    /// <summary>Why the recorded attendance is being changed. Required.</summary>
    public string? Reason { get; init; }
}
