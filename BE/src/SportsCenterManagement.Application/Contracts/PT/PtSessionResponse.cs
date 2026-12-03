namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class PtSessionResponse
{
    public Guid PTSessionId { get; init; }
    public string PTNumber { get; init; } = string.Empty;
    public Guid MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public Guid CoachId { get; init; }
    public string CoachName { get; init; } = string.Empty;
    public string CoachEmployeeNumber { get; init; } = string.Empty;
    public Guid MembershipId { get; init; }
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime BookedAt { get; init; }
    public string? Location { get; init; }
    public string? Notes { get; init; }
    public DateTime? CancelledAt { get; init; }
    public string? CancellationReason { get; init; }

    /// <summary>Null until the session is completed and the attendance row exists.</summary>
    public Guid? AttendanceId { get; init; }

    public string? AttendanceStatus { get; init; }

    /// <summary>Who recorded the attendance row (the confirmer of a no-show).</summary>
    public string? AttendanceRecordedBy { get; init; }

    public DateTime? AttendanceRecordedAt { get; init; }
}
