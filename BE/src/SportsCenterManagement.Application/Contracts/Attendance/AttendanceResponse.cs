namespace SportsCenterManagement.Application.Contracts.Attendance;

public sealed class AttendanceResponse
{
    public Guid AttendanceId { get; init; }
    /// <summary>The class session; empty when the row belongs to a PT session.</summary>
    public Guid SessionId { get; init; }

    /// <summary>Set instead of <see cref="SessionId"/> when the row belongs to a PT session.</summary>
    public Guid? PTSessionId { get; init; }

    /// <summary>The class booking; empty when the row belongs to a PT session.</summary>
    public Guid BookingId { get; init; }
    public Guid MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTime? CheckInAt { get; init; }
    public DateTime? CheckOutAt { get; init; }
    public string? Notes { get; init; }
    public DateTime RecordedAt { get; init; }
    public bool IsLocked { get; init; }
}

public sealed class AttendanceResult
{
    private AttendanceResult(
        AttendanceResponse? attendance,
        string? errorCode,
        string? detail)
    {
        Attendance = attendance;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Attendance is not null;
    public AttendanceResponse? Attendance { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static AttendanceResult Success(AttendanceResponse attendance)
        => new(attendance, null, null);

    public static AttendanceResult Failure(string errorCode, string detail)
        => new(null, errorCode, detail);
}
