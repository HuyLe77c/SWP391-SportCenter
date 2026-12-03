using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class BenefitDefinition
{
    private static readonly string[] AllowedTypes =
        ["GymAccess", "GroupClass", "PersonalTraining", "SportAccess", "TimeWindow", "Extra"];

    [Required]
    [StringLength(30)]
    public string Type { get; init; } = string.Empty;

    [Range(0, 10000)]
    public int? Value { get; init; }

    [StringLength(20)]
    public string? Unit { get; init; }

    public bool IsUnlimited { get; init; }

    [StringLength(500)]
    public string? Description { get; init; }

    public static bool IsAllowedType(string type)
        => AllowedTypes.Contains(type, StringComparer.OrdinalIgnoreCase);
}
