namespace SportsCenterManagement.Domain.Entities;

public sealed class Payment
{
    public string? Provider { get; set; }
    public string? TransferReference { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string? BankCode { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankSubAccount { get; set; }
    public string? AccountHolder { get; set; }
    public string? FulfillmentSnapshotJson { get; set; }
    public long? ProviderTransactionId { get; set; }
    public bool IsTest { get; set; }
    public Guid PaymentId { get; set; }
    public string PaymentNumber { get; set; } = string.Empty;
    public Guid OrderId { get; set; }
    public Guid MemberId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "VND";
    public string Method { get; set; } = "Cash";
    public string Status { get; set; } = "Pending";
    public DateTime? PaidAt { get; set; }
    public Guid? ReceivedBy { get; set; }
    public string? ReceiptCode { get; set; }
    public DateTime? ReceiptTime { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] Version { get; set; } = [];
}
