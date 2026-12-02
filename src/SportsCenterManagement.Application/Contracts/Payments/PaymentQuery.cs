namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class PaymentQuery
{
    public DateTime? CreatedFrom { get; init; }
    public DateTime? CreatedTo { get; init; }
    public DateTime? PaidFrom { get; init; }
    public DateTime? PaidTo { get; init; }
    public string? Method { get; init; }
    public string? Status { get; init; }
    public Guid? ReceivedByEmployeeId { get; init; }
    public Guid? MemberId { get; init; }
    public Guid? OrderId { get; init; }

    /// <summary>Payment number, receipt code, order number or member name.</summary>
    public string? Search { get; init; }

    public string? SortBy { get; init; }
    public string? SortDirection { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}
