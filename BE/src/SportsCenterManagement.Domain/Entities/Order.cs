namespace SportsCenterManagement.Domain.Entities;

public sealed class Order
{
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public Guid MemberId { get; set; }
    public Guid? PlanId { get; set; }
    public string OrderType { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal? TotalAmount { get; set; }
    public string Status { get; set; } = "PendingPayment";
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public byte[] Version { get; set; } = [];
}
