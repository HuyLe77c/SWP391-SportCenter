namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class MembershipResponse
{
    public Guid MembershipId { get; init; }
    public string MembershipNumber { get; init; } = string.Empty;
    public Guid MemberId { get; init; }
    public Guid PlanId { get; init; }
    public Guid PaymentId { get; init; }
    public Guid? RenewedFromId { get; init; }
    public string PlanName { get; init; } = string.Empty;
    public decimal PriceAtPurchase { get; init; }
    public IReadOnlyCollection<BenefitDefinition> Benefits { get; init; } = [];
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime? PauseStartAt { get; init; }
    public DateTime? PauseEndAt { get; init; }
    public DateTime? CancelledAt { get; init; }
    public string? CancellationReason { get; init; }
    public DateTime CreatedAt { get; init; }
}
