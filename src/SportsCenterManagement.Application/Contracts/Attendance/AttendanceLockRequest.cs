namespace SportsCenterManagement.Application.Contracts.Attendance;

public sealed class AttendanceLockRequest
{
    /// <summary>Required to unlock, optional when locking.</summary>
    public string? Reason { get; init; }
}
