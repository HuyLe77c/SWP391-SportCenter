using System.Text.Json;

namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class PaymentResult
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private PaymentResult(PaymentResponse? payment, string? errorCode, string? detail, bool replayed)
    {
        Payment = payment;
        ErrorCode = errorCode;
        Detail = detail;
        Replayed = replayed;
    }

    public bool Succeeded => Payment is not null;
    public PaymentResponse? Payment { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    /// <summary>True when the answer came from an earlier request with the same Idempotency-Key.</summary>
    public bool Replayed { get; }

    public static PaymentResult Success(PaymentResponse payment) => new(payment, null, null, false);

    public static PaymentResult Replay(string storedJson)
        => new(JsonSerializer.Deserialize<PaymentResponse>(storedJson, JsonOptions), null, null, true);

    public static PaymentResult Failure(string errorCode, string detail) => new(null, errorCode, detail, false);
}
