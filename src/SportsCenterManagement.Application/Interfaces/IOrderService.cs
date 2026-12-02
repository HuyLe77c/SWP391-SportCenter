using SportsCenterManagement.Application.Contracts.Payments;

namespace SportsCenterManagement.Application.Interfaces;

public interface IOrderService
{
    Task<OrderResult> CreateAsync(
        CreateOrderRequest request,
        string? actorUserId,
        bool isStaff,
        string? ipAddress,
        string? idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<OrderResult> GetAsync(
        Guid orderId,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default);
}
