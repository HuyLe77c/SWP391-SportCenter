namespace SportsCenterManagement.Application.Contracts.Memberships;

public static class MembershipErrorCodes
{
    public const string AmountMismatch = "PAYMENT_AMOUNT_MISMATCH";
    public const string IdempotencyKeyRequired = "IDEMPOTENCY_KEY_REQUIRED";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";
    public const string IdempotencyInProgress = "IDEMPOTENCY_IN_PROGRESS";
    public const string PlanNotFound = "PLAN_NOT_FOUND";
    public const string PlanInactive = "PLAN_INACTIVE";
    public const string PlanCodeExists = "PLAN_CODE_EXISTS";
    public const string MembershipNotFound = "MEMBERSHIP_NOT_FOUND";
    public const string MembershipAlreadyActive = "MEMBERSHIP_ALREADY_ACTIVE";
    public const string MemberNotFound = "MEMBER_NOT_FOUND";
    public const string MemberInactive = "MEMBER_INACTIVE";
    public const string ReceiverRequired = "PAYMENT_RECEIVER_REQUIRED";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
