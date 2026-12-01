using Microsoft.Extensions.Options;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Tests;

public sealed class JwtOptionsTests
{
    [Fact]
    public void EnsureValidRejectsShortSigningKey()
    {
        var options = new JwtOptions
        {
            Issuer = "sports-center-api",
            Audience = "sports-center-client",
            SigningKey = "too-short",
            AccessTokenMinutes = 60,
        };

        var exception = Assert.Throws<OptionsValidationException>(options.EnsureValid);

        Assert.Contains("32-byte", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureValidRejectsInvalidRefreshTokenLifetime()
    {
        var options = new JwtOptions
        {
            Issuer = "sports-center-api",
            Audience = "sports-center-client",
            SigningKey = "test-signing-key-must-have-at-least-thirty-two-bytes",
            AccessTokenMinutes = 60,
            RefreshTokenDays = 0,
        };

        Assert.Throws<OptionsValidationException>(options.EnsureValid);
    }

    [Fact]
    public void EnsureValidAcceptsConfiguredValues()
    {
        var options = new JwtOptions
        {
            Issuer = "sports-center-api",
            Audience = "sports-center-client",
            SigningKey = "test-signing-key-must-have-at-least-thirty-two-bytes",
            AccessTokenMinutes = 60,
        };

        var exception = Record.Exception(options.EnsureValid);

        Assert.Null(exception);
    }
}
