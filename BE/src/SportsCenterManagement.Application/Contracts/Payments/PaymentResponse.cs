namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class PaymentResponse
{
    public Guid PaymentId { get; init; }
    public string PaymentNumber { get; init; } = string.Empty;
    public Guid OrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public Guid MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "VND";
    public string? Provider { get; init; }
    public long? ProviderTransactionId { get; init; }
    public bool IsTest { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public PaymentInstructionsResponse? PaymentInstructions { get; init; }
    public string Method { get; init; } = "Cash";
    public string Status { get; init; } = string.Empty;
    public DateTime? PaidAt { get; init; }
    public Guid? ReceivedByEmployeeId { get; init; }
    public string? ReceivedByName { get; init; }
    public string? ReceiptCode { get; init; }
    public DateTime? ReceiptTime { get; init; }
    public DateTime CreatedAt { get; init; }
}
