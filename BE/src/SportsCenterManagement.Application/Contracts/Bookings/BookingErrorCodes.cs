namespace SportsCenterManagement.Application.Contracts.Bookings;

public static class BookingErrorCodes
{
    public const string NotFound = "BOOKING_NOT_FOUND";
    public const string RegistrationType = "BOOKING_REGISTRATION_TYPE";
    public const string Duplicate = "BOOKING_DUPLICATE";
    public const string AlreadyCancelled = "BOOKING_CANCELLED";
    public const string CancellationExpired = "BOOKING_CANCELLATION_EXPIRED";
    public const string TimeConflict = "BOOKING_TIME_CONFLICT";

    public const string SessionNotFound = "CLASS_SESSION_NOT_FOUND";
    public const string SessionFull = "CLASS_SESSION_FULL";
    public const string SessionCancelled = "CLASS_SESSION_CANCELLED";
    public const string SessionClosed = "CLASS_SESSION_CLOSED";
    public const string ClassNotFound = "CLASS_NOT_FOUND";

    public const string MemberBlocked = "MEMBER_BLOCKED";
    public const string MemberNotFound = "MEMBER_NOT_FOUND";
    public const string MembershipNotFound = "MEMBERSHIP_NOT_FOUND";
    public const string MembershipExpired = "MEMBERSHIP_EXPIRED";
    public const string MembershipSuspended = "MEMBERSHIP_SUSPENDED";
    public const string MembershipCancelled = "MEMBERSHIP_CANCELLED";
    public const string BenefitInvalid = "MEMBERSHIP_BENEFIT_INVALID";
    public const string InsufficientCredit = "MEMBERSHIP_INSUFFICIENT_CREDIT";

    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
