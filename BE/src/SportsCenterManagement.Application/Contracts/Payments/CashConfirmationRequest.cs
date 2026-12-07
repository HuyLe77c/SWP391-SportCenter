namespace SportsCenterManagement.Application.Contracts.Payments;

/// <summary>
/// PAY-002. <see cref="Amount"/> is the money the employee actually counted; it must
/// match the pending payment, so the caller can never settle an order for less.
/// </summary>
public sealed class CashConfirmationRequest
{
    /// <summary>Optional confirmation of the signed-in employee ID. Another employee is forbidden.</summary>
    public Guid? ReceivedByEmployeeId { get; init; }
    public decimal? Amount { get; init; }
}
