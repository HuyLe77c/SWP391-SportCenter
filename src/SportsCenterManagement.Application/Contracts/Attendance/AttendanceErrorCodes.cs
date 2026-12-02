namespace SportsCenterManagement.Application.Contracts.Attendance;

public static class AttendanceErrorCodes
{
    public const string SessionNotFound = "CLASS_SESSION_NOT_FOUND";
    public const string SessionCancelled = "CLASS_SESSION_CANCELLED";
    public const string SessionClosed = "CLASS_SESSION_CLOSED";
    public const string PtSessionNotFound = "PT_SESSION_NOT_FOUND";
    public const string BookingNotFound = "BOOKING_NOT_FOUND";
    public const string BookingCancelled = "BOOKING_CANCELLED";
    public const string Duplicate = "ATTENDANCE_DUPLICATE";
    public const string NotFound = "ATTENDANCE_NOT_FOUND";
    public const string Locked = "ATTENDANCE_LOCKED";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
