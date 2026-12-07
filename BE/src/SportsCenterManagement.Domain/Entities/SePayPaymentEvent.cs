namespace SportsCenterManagement.Domain.Entities;

public sealed class SePayPaymentEvent
{
    public long ProviderTransactionId { get; set; }
    public bool IsTest { get; set; }
    public string Gateway { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string? SubAccount { get; set; }
    public DateTime TransactionAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public decimal Amount { get; set; }
    public string Direction { get; set; } = "";
    public string? TransferReference { get; set; }
    public string? ReferenceCode { get; set; }
    public Guid? PaymentId { get; set; }
    public string Disposition { get; set; } = "Unmatched";
    public string Reason { get; set; } = "";
    public string PayloadDigest { get; set; } = "";
    public int PayloadConflictCount { get; set; }
    public DateTime? LastConflictAt { get; set; }
    public byte[] Version { get; set; } = [];
}
