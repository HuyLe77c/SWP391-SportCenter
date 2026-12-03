namespace SportsCenterManagement.Application.Contracts.Payments;

/// <summary>
/// PAY-001. The client sends what is being sold, never what it costs; the backend
/// reads the price from the plan catalogue.
/// </summary>
public sealed class CreateOrderRequest
{
    public Guid? MemberId { get; init; }
    public string? OrderType { get; init; }
    public Guid? PlanId { get; init; }
}
