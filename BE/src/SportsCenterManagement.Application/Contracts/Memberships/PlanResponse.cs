namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class PlanResponse
{
    public Guid PlanId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public decimal Price { get; init; }
    public int Priority { get; init; } = 1;

    public int DurationValue { get; init; }
    public string DurationUnit { get; init; } = string.Empty;
    public IReadOnlyCollection<BenefitDefinition> Benefits { get; init; } = [];
    public bool IsActive { get; init; }
    public DateTime? EffectiveFrom { get; init; }
    public DateTime? EffectiveTo { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}
