namespace SportsCenterManagement.Application.Contracts.Sessions;

public static class SessionErrorCodes
{
    public const string NotFound = "CLASS_SESSION_NOT_FOUND";
    public const string ClassNotFound = "CLASS_NOT_FOUND";
    public const string ClassArchived = "CLASS_ARCHIVED";
    public const string Cancelled = "CLASS_SESSION_CANCELLED";
    public const string Closed = "CLASS_SESSION_CLOSED";
    public const string InPast = "CLASS_SESSION_IN_PAST";
    public const string InvalidTime = "CLASS_SESSION_INVALID_TIME";
    public const string InvalidCapacity = "CLASS_SESSION_CAPACITY_INVALID";
    public const string HasBookings = "CLASS_SESSION_HAS_BOOKINGS";
    public const string CoachNotFound = "COACH_NOT_FOUND";
    public const string CoachNotAvailable = "COACH_NOT_AVAILABLE";
    public const string CoachTimeConflict = "COACH_TIME_CONFLICT";
    public const string CoachAlreadyAssigned = "COACH_ALREADY_ASSIGNED";
    public const string RoomNotFound = "ROOM_NOT_FOUND";
    public const string RoomInactive = "ROOM_INACTIVE";
    public const string RoomTimeConflict = "ROOM_TIME_CONFLICT";
    public const string RoomCapacityExceeded = "ROOM_CAPACITY_EXCEEDED";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
