namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class OrderResult
{
    private OrderResult(OrderResponse? order, string? errorCode, string? detail)
    {
        Order = order;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Order is not null;
    public OrderResponse? Order { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static OrderResult Success(OrderResponse order) => new(order, null, null);
    public static OrderResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
