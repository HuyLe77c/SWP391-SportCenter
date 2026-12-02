namespace SportsCenterManagement.Application.Contracts.PT;

public static class PtErrorCodes
{
    public const string NotFound = "PT_SESSION_NOT_FOUND";
    public const string InPast = "PT_SESSION_IN_PAST";
    public const string TimeConflict = "PT_TIME_CONFLICT";
    public const string SlotUnavailable = "PT_SLOT_UNAVAILABLE";
    public const string AlreadyCancelled = "PT_SESSION_ALREADY_CANCELLED";
    public const string AlreadyCompleted = "PT_SESSION_ALREADY_COMPLETED";
    public const string Started = "PT_SESSION_STARTED";
    public const string NotStarted = "PT_SESSION_NOT_STARTED";
    public const string CancellationExpired = "PT_CANCELLATION_EXPIRED";

    public const string CoachNotFound = "COACH_NOT_FOUND";
    public const string CoachNotAvailable = "COACH_NOT_AVAILABLE";
    public const string CoachTimeConflict = "COACH_TIME_CONFLICT";

    public const string MemberBlocked = "MEMBER_BLOCKED";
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
