using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class CreatePlanRequest
{
    [StringLength(30, MinimumLength = 2)]
    public string? Code { get; init; }

    [Required]
    [StringLength(150, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; init; }

    [Range(0, 999999999)]
    public decimal Price { get; init; }

    [Range(1, int.MaxValue)]
    public int Priority { get; init; } = 1;

    [Range(1, 3650)]
    public int DurationValue { get; init; }

    [Required]
    [StringLength(5)]
    public string DurationUnit { get; init; } = string.Empty;

    public IReadOnlyCollection<BenefitDefinition> Benefits { get; init; } = [];

    public DateTime? EffectiveFrom { get; init; }

    public DateTime? EffectiveTo { get; init; }

    public bool IsActive { get; init; } = true;
}
