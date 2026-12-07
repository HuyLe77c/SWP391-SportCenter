namespace SportsCenterManagement.Application.Contracts.Payments;

public static class PaymentErrorCodes
{
    public const string ProviderUnavailable = "PAYMENT_PROVIDER_UNAVAILABLE";
    public const string PendingMethodConflict = "PAYMENT_PENDING_METHOD_CONFLICT";
    public const string OrderNotFound = "ORDER_NOT_FOUND";
    public const string PaymentNotFound = "PAYMENT_NOT_FOUND";
    public const string MemberNotFound = "MEMBER_NOT_FOUND";
    public const string PlanNotFound = "PLAN_NOT_FOUND";
    public const string MemberInactive = "MEMBER_INACTIVE";
    public const string PlanInactive = "PLAN_INACTIVE";
    public const string OrderAlreadyPaid = "ORDER_ALREADY_PAID";
    public const string OrderCancelled = "ORDER_CANCELLED";
    public const string OrderTypeUnsupported = "ORDER_TYPE_UNSUPPORTED";
    public const string PaymentAlreadySucceeded = "PAYMENT_ALREADY_SUCCEEDED";
    public const string PaymentInvalidStatus = "PAYMENT_INVALID_STATUS";
    public const string PaymentAmountInvalid = "PAYMENT_AMOUNT_INVALID";
    public const string PaymentAmountMismatch = "PAYMENT_AMOUNT_MISMATCH";
    public const string PaymentMethodUnsupported = "PAYMENT_METHOD_UNSUPPORTED";
    public const string ReceiverRequired = "PAYMENT_RECEIVER_REQUIRED";
    public const string ReceiverNotFound = "PAYMENT_RECEIVER_NOT_FOUND";
    public const string MembershipAlreadyActive = "MEMBERSHIP_ALREADY_ACTIVE";
    public const string ReceiptNotAvailable = "RECEIPT_NOT_AVAILABLE";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";
    public const string IdempotencyInProgress = "IDEMPOTENCY_IN_PROGRESS";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
