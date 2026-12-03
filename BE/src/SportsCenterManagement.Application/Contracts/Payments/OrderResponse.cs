namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class OrderResponse
{
    public Guid OrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public Guid MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public Guid? PlanId { get; init; }
    public string? PlanName { get; init; }
    public string OrderType { get; init; } = string.Empty;
    public decimal Subtotal { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal TaxAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public string Status { get; init; } = string.Empty;
    public Guid? SucceededPaymentId { get; init; }
    public DateTime CreatedAt { get; init; }
}
