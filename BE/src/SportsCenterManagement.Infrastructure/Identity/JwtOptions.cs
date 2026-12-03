using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace SportsCenterManagement.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    [Required]
    [MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 1440)]
    public int AccessTokenMinutes { get; init; } = 60;

    [Range(1, 90)]
    public int RefreshTokenDays { get; init; } = 7;

    public void EnsureValid()
    {
        if (string.IsNullOrWhiteSpace(Issuer)
            || string.IsNullOrWhiteSpace(Audience)
            || string.IsNullOrWhiteSpace(SigningKey)
            || System.Text.Encoding.UTF8.GetByteCount(SigningKey) < 32
            || AccessTokenMinutes is < 1 or > 1440
            || RefreshTokenDays is < 1 or > 90)
        {
            throw new OptionsValidationException(
                SectionName,
                typeof(JwtOptions),
                ["Jwt must define a non-empty issuer, audience, 32-byte signing key, 1–1440 minute access-token lifetime and 1–90 day refresh-token lifetime."]);
        }
    }
}
