using Microsoft.AspNetCore.Http;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Payments;

namespace SportsCenterManagement.Api.Controllers;

internal static class PaymentProblemMapping
{
    public static int StatusFor(string? errorCode) => errorCode switch
    {
        PaymentErrorCodes.ProviderUnavailable => StatusCodes.Status503ServiceUnavailable,
        PaymentErrorCodes.OrderNotFound
            or PaymentErrorCodes.PaymentNotFound
            or PaymentErrorCodes.MemberNotFound
            or PaymentErrorCodes.PlanNotFound
            or PaymentErrorCodes.ReceiverNotFound
            or MembershipErrorCodes.MembershipNotFound
            => StatusCodes.Status404NotFound,
        PaymentErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        PaymentErrorCodes.PendingMethodConflict
            or PaymentErrorCodes.OrderAlreadyPaid
            or PaymentErrorCodes.PaymentAlreadySucceeded
            or PaymentErrorCodes.PaymentAmountMismatch
            or PaymentErrorCodes.MemberInactive
            or PaymentErrorCodes.PlanInactive
            or PaymentErrorCodes.MembershipAlreadyActive
            or PaymentErrorCodes.IdempotencyKeyReused
            or PaymentErrorCodes.ConcurrencyConflict
            => StatusCodes.Status409Conflict,
        PaymentErrorCodes.OrderCancelled
            or PaymentErrorCodes.OrderTypeUnsupported
            or PaymentErrorCodes.PaymentInvalidStatus
            or PaymentErrorCodes.PaymentMethodUnsupported
            or PaymentErrorCodes.ReceiptNotAvailable
            or PaymentErrorCodes.IdempotencyInProgress
            => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status400BadRequest,
    };

    public static string TitleFor(string? errorCode) => errorCode switch
    {
        PaymentErrorCodes.OrderNotFound or PaymentErrorCodes.PaymentNotFound => "Payment resource not found",
        PaymentErrorCodes.Forbidden => "Payment access denied",
        PaymentErrorCodes.OrderAlreadyPaid => "Order already paid",
        _ => "Payment operation failed",
    };
}
