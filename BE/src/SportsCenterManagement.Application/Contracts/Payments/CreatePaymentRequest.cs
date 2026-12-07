namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class CreatePaymentRequest
{
    public Guid OrderId { get; init; }

    public string? Provider { get; init; }

    /// <summary>Cash or BankTransfer; BankTransfer uses SePay.</summary>
    public string? Method { get; init; }
}
