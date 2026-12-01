namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class ReceiptResult
{
    private ReceiptResult(ReceiptResponse? receipt, string? errorCode, string? detail)
    {
        Receipt = receipt;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Receipt is not null;
    public ReceiptResponse? Receipt { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static ReceiptResult Success(ReceiptResponse receipt) => new(receipt, null, null);
    public static ReceiptResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
