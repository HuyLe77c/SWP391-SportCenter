using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class UpdatePlanRequest
{
    [StringLength(150, MinimumLength = 1)]
    public string? Name { get; init; }

    [StringLength(1000)]
    public string? Description { get; init; }

    [Range(0, 999999999)]
    public decimal? Price { get; init; }

    [Range(1, int.MaxValue)]
    public int? Priority { get; init; }

    [Range(1, 3650)]
    public int? DurationValue { get; init; }

    [StringLength(5)]
    public string? DurationUnit { get; init; }

    public IReadOnlyCollection<BenefitDefinition>? Benefits { get; init; }

    public DateTime? EffectiveFrom { get; init; }

    public DateTime? EffectiveTo { get; init; }

    public bool? IsActive { get; init; }
}
