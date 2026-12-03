using SportsCenterManagement.Application.Contracts.Payments;

namespace SportsCenterManagement.Application.Interfaces;

public interface IPaymentService
{
    Task<PaymentResult> CreateAsync(
        CreatePaymentRequest request,
        string? actorUserId,
        bool isStaff,
        string? ipAddress,
        string? idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> ConfirmCashAsync(
        Guid paymentId,
        CashConfirmationRequest request,
        string? actorUserId,
        bool isStaff,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> GetAsync(
        Guid paymentId,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default);

    Task<PaymentPageResponse> ListAsync(
        PaymentQuery query,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default);

    Task<ReceiptResult> GetReceiptAsync(
        Guid paymentId,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default);
}
