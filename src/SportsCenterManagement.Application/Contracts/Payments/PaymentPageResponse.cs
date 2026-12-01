namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class PaymentPageResponse
{
    public IReadOnlyList<PaymentResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }

    /// <summary>Sum of Succeeded payments only; Pending and Failed never count as collected.</summary>
    public decimal TotalCollectedAmount { get; init; }
    public int SucceededCount { get; init; }
    public int PendingCount { get; init; }
    public int FailedCount { get; init; }
}
