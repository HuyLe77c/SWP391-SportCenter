using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.IdentityModel.Tokens;

namespace SportsCenterManagement.Tests;

public sealed class ApiSecurityIntegrationTests
{
    private const string Audience = "sports-center-client";
    private const string Issuer = "sports-center-api";
    private const string SigningKey = "integration-test-signing-key-must-have-at-least-thirty-two-bytes";

    [Fact]
    public async Task ProtectedEndpointWithoutTokenReturnsUnauthorized()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/diagnostics/me");

        await AssertProblemResponse(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LoginWithUnknownCredentialsReturnsSafeUnauthorizedProblem()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            login = "missing-user",
            password = "UnknownPassword123",
        });
        var content = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("missing-user", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagerEndpointRejectsMemberRole()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(factory, "test-member@example.test"));

        var response = await client.GetAsync("/api/diagnostics/manager");

        await AssertProblemResponse(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ManagerEndpointAcceptsCenterManagerRole()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(factory, "test-manager@example.test"));

        var response = await client.GetAsync("/api/diagnostics/manager");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpointRejectsExpiredOrWrongIssuerToken()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateToken("Member", issuer: "wrong-issuer"));
        var wrongIssuerResponse = await client.GetAsync("/api/diagnostics/me");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateToken("Member", expiresAtUtc: DateTime.UtcNow.AddMinutes(-1)));
        var expiredResponse = await client.GetAsync("/api/diagnostics/me");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongIssuerResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, expiredResponse.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpointRejectsWrongAudienceAndSignature()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateToken("Member", audience: "wrong-audience"));
        var wrongAudienceResponse = await client.GetAsync("/api/diagnostics/me");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", CreateToken("Member", signingKey: "another-signing-key-that-is-at-least-thirty-two-bytes"));
        var wrongSignatureResponse = await client.GetAsync("/api/diagnostics/me");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongAudienceResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongSignatureResponse.StatusCode);
    }

    [Fact]
    public void StartupRejectsShortSigningKey()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder
                .UseEnvironment("Development")
                .UseSetting("Api:LegacyResponses", "true")
                .UseSetting("Seed:Enabled", "false")
                .UseSetting("ConnectionStrings:SportsCenterManagement", "Server=.;Database=SportsCenterManagement;Integrated Security=True;TrustServerCertificate=True")
                .UseSetting("Jwt:Issuer", Issuer)
                .UseSetting("Jwt:Audience", Audience)
                .UseSetting("Jwt:SigningKey", "short"));

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("32-byte", exception.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DiagnosticsAreUnavailableOutsideDevelopment()
    {
        using var factory = CreateFactory("Production");
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(factory, "test-manager@example.test"));

        var response = await client.GetAsync("/api/diagnostics/manager");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UnknownRouteReturnsProblemDetails()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(factory, "test-member@example.test"));

        var response = await client.GetAsync("/api/unknown-route");

        await AssertProblemResponse(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ExceptionResponseDoesNotExposeSensitiveDetails()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(factory, "test-manager@example.test"));

        var response = await client.GetAsync("/api/diagnostics/throw");
        var content = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("traceId", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Fake SQL secret", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SwaggerIsAvailableInDevelopment()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");
        var document = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("security", document, StringComparison.OrdinalIgnoreCase);
    }

    // Use an isolated identity store; a signed token must also name a live account.
    private static WebApplicationFactory<Program> CreateFactory(string environmentName = "Development")
    {
        var factory = TestApiFactory.Create().WithWebHostBuilder(builder => builder
            .UseEnvironment(environmentName).UseSetting("Jwt:SigningKey",SigningKey));
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var roleName in new[] { "Member", "CenterManager" })
        {
            if (!roles.RoleExistsAsync(roleName).GetAwaiter().GetResult())
            {
                Assert.True(roles.CreateAsync(new IdentityRole(roleName)).GetAwaiter().GetResult().Succeeded);
            }
        }

        foreach (var (email, role) in new[]
        {
            ("test-member@example.test", "Member"),
            ("test-manager@example.test", "CenterManager"),
        })
        {
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                AccountStatus = "Active",
            };
            Assert.True(users.CreateAsync(user, "AccountPassword123!").GetAwaiter().GetResult().Succeeded);
            Assert.True(users.AddToRoleAsync(user, role).GetAwaiter().GetResult().Succeeded);
        }

        return factory;
    }

    private static async Task<string> LoginAsync(WebApplicationFactory<Program> factory, string email)
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            login = email,
            password = "AccountPassword123!",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("accessToken").GetString()!;
    }

    private static string CreateToken(
        string role,
        string? issuer = null,
        string? audience = null,
        string? signingKey = null,
        DateTime? expiresAtUtc = null)
    {
        var expires = expiresAtUtc ?? DateTime.UtcNow.AddMinutes(5);
        var notBefore = expires < DateTime.UtcNow ? expires.AddMinutes(-1) : DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: issuer ?? Issuer,
            audience: audience ?? Audience,
            claims: [
                new Claim(JwtRegisteredClaimNames.Sub, "test-user"),
                new Claim(ClaimTypes.NameIdentifier, "test-user"),
                new Claim("security_stamp", string.Empty),
                new Claim(ClaimTypes.Role, role),
            ],
            notBefore: notBefore,
            expires: expires,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey ?? SigningKey)),
                SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static async Task AssertProblemResponse(HttpResponseMessage response, HttpStatusCode statusCode)
    {
        var content = await response.Content.ReadAsStringAsync();

        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("traceId", content, StringComparison.Ordinal);
    }
}
