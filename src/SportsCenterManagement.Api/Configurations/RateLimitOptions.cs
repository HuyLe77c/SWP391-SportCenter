using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Api.Configurations;

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    [Range(1, 1000)]
    public int LoginPermitLimit { get; init; } = 10;

    [Range(1, 1000)]
    public int RefreshPermitLimit { get; init; } = 30;

    [Range(1, 1000)]
    public int RecoveryPermitLimit { get; init; } = 5;

    [Range(1, 3600)]
    public int WindowSeconds { get; init; } = 60;
}
