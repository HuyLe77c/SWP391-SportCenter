namespace SportsCenterManagement.Domain.Entities;

public sealed class Membership
{
    public Guid MembershipId { get; set; }
    public string MembershipNumber { get; set; } = string.Empty;
    public Guid MemberId { get; set; }
    public Guid PlanId { get; set; }
    public Guid PaymentId { get; set; }
    public Guid? RenewedFromId { get; set; }
    public string PlanNameAtPurchase { get; set; } = string.Empty;
    public decimal PriceAtPurchase { get; set; }
    public string BenefitsAtPurchaseJson { get; set; } = string.Empty;
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? PauseStartAt { get; set; }
    public DateTime? PauseEndAt { get; set; }
    public string? PauseReason { get; set; }
    public string? PauseApprovedBy { get; set; }
    public DateTime? PauseApprovedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public byte[] Version { get; set; } = [];
}
