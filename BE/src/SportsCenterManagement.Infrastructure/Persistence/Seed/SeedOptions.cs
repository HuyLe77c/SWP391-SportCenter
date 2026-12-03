using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Infrastructure.Persistence.Seed;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public bool Enabled { get; init; }

    [EmailAddress]
    public string? AdminEmail { get; init; }

    [MinLength(12)]
    public string? AdminPassword { get; init; }
}
