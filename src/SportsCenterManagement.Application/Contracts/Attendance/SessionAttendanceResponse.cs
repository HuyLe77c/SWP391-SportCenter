namespace SportsCenterManagement.Application.Contracts.Attendance;

public sealed class SessionAttendanceResponse
{
    public Guid SessionId { get; init; }
    public Guid ClassId { get; init; }
    public string ClassName { get; init; } = string.Empty;
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public string SessionStatus { get; init; } = string.Empty;
    public bool IsLocked { get; init; }
    public DateTime? AttendanceLockedAt { get; init; }
    public IReadOnlyCollection<AttendanceRecordResponse> Records { get; init; } = [];
}

public sealed class AttendanceRecordResponse
{
    public Guid BookingId { get; init; }
    public Guid MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public Guid? AttendanceId { get; init; }

    /// <summary>Null while the member has not been marked yet.</summary>
    public string? Status { get; init; }

    public DateTime? CheckInAt { get; init; }
    public DateTime? CheckOutAt { get; init; }
    public DateTime? RecordedAt { get; init; }
    public string? Notes { get; init; }

    /// <summary>True once the row itself is frozen, independently of the session flag.</summary>
    public bool IsLocked { get; init; }
}
