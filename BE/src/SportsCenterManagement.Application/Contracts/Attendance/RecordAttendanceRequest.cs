namespace SportsCenterManagement.Application.Contracts.Attendance;

public sealed class RecordAttendanceRequest
{
    public IReadOnlyCollection<AttendanceEntryRequest> Entries { get; init; } = [];
}

public sealed class AttendanceEntryRequest
{
    public Guid BookingId { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset? CheckInAt { get; init; }
    public DateTimeOffset? CheckOutAt { get; init; }
    public string? Notes { get; init; }
}
