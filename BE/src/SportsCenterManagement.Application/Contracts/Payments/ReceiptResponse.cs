namespace SportsCenterManagement.Application.Contracts.Payments;

/// <summary>
/// PAY-005. This is an internal receipt for money the centre received; it is not a
/// legally valid electronic invoice, because no e-invoice provider is integrated.
/// </summary>
public sealed class ReceiptResponse
{
    public string DocumentType { get; init; } = "InternalReceipt";
    public string ReceiptCode { get; init; } = string.Empty;
    public DateTime IssuedAt { get; init; }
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
    public DateTime? PaidAt { get; init; }
    public Guid? ReceivedByEmployeeId { get; init; }
    public string? ReceivedByName { get; init; }
    public string Disclaimer { get; init; } =
        "Internal receipt. Not a valid electronic invoice.";
}
