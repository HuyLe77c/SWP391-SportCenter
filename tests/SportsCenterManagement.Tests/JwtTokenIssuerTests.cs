using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Infrastructure.Identity;

namespace SportsCenterManagement.Tests;

public sealed class JwtTokenIssuerTests
{
    private static readonly string[] CenterManagerRole = ["CenterManager"];

    [Fact]
    public void CreateIssuesATokenWithIdentityAndRoleClaims()
    {
        var issuer = new JwtTokenIssuer(Options.Create(new JwtOptions
        {
            Issuer = "sports-center-api",
            Audience = "sports-center-client",
            SigningKey = "test-signing-key-must-have-at-least-thirty-two-bytes",
            AccessTokenMinutes = 60,
        }));
        var user = new ApplicationUser
        {
            Id = "user-123",
            UserName = "manager",
            Email = "manager@example.test",
        };
        var refreshToken = new IssuedRefreshToken("user-123", "refresh-token-value", DateTimeOffset.UtcNow.AddDays(7));

        var token = issuer.Create(user, CenterManagerRole, refreshToken);

        Assert.NotEmpty(token.AccessToken);
        Assert.Equal("Bearer", token.TokenType);
        Assert.Equal("user-123", token.UserId);
        Assert.Equal("manager", token.UserName);
        Assert.Contains("CenterManager", token.Roles);
        Assert.Equal("refresh-token-value", token.RefreshToken);
        Assert.Equal(refreshToken.ExpiresAtUtc, token.RefreshTokenExpiresAtUtc);
        Assert.True(token.ExpiresAtUtc > DateTimeOffset.UtcNow);

        var parsed = new JwtSecurityTokenHandler().ReadJwtToken(token.AccessToken);
        Assert.Equal("user-123", parsed.Subject);
        Assert.Contains(parsed.Claims, claim => claim.Type == ClaimTypes.Role && claim.Value == "CenterManager");
    }
}
