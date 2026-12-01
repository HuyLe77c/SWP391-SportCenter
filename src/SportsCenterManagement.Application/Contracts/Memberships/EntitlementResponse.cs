namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class EntitlementResponse
{
    public bool Allowed { get; init; }
    public Guid? MembershipId { get; init; }
    public string? MembershipStatus { get; init; }
    public DateTime? StartAt { get; init; }
    public DateTime? EndAt { get; init; }
    public string? BenefitType { get; init; }
    public BenefitDefinition? Benefit { get; init; }
    public string Reason { get; init; } = string.Empty;
}
