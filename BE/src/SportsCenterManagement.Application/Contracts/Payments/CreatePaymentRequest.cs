namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class CreatePaymentRequest
{
    public Guid OrderId { get; init; }

    /// <summary>Cash is the only method the approved schema stores.</summary>
    public string? Method { get; init; }
}
