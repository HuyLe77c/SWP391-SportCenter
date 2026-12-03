using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class AuthEndpointsTests
{
    private const string Issuer = "sports-center-api";
    private const string Audience = "sports-center-client";
    private const string SigningKey = "integration-test-signing-key-must-have-thirty-two-bytes";
    private const string Email = "endpoint-member@example.test";
    private const string Password = "MemberPassword123!";
    private const string NewPassword = "NewMemberPassword456";

    [Fact]
    public async Task MeReturnsTheCurrentAccountWithRoles()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        await AuthenticateAsync(client);

        var response = await client.GetAsync("/api/v1/auth/me");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Email, root.GetProperty("email").GetString());
        Assert.Equal("Active", root.GetProperty("status").GetString());
        Assert.Contains("Member", root.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
    }

    [Fact]
    public async Task MeRejectsAnonymousCaller()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ChangePasswordReplacesThePassword()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        await AuthenticateAsync(client);

        var response = await client.PostAsJsonAsync("/api/v1/auth/change-password", new
        {
            currentPassword = Password,
            newPassword = NewPassword,
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var audit = await db.ChangeHistory.SingleAsync();
            Assert.Equal("ChangePassword", audit.Action);
            Assert.Equal("User", audit.RecordType);
        }

        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginStatusAsync(client, Password));
        Assert.Equal(HttpStatusCode.OK, await LoginStatusAsync(client, NewPassword));
    }

    [Fact]
    public async Task ChangePasswordWithWrongCurrentPasswordReturnsStableCode()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        await AuthenticateAsync(client);

        var response = await client.PostAsJsonAsync("/api/v1/auth/change-password", new
        {
            currentPassword = "WrongPassword123!",
            newPassword = NewPassword,
        });
        var content = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("AUTH_INVALID_CREDENTIALS", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangePasswordRejectsTheCurrentPasswordAsNewPassword()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        await AuthenticateAsync(client);

        var response = await client.PostAsJsonAsync("/api/v1/auth/change-password", new
        {
            currentPassword = Password,
            newPassword = Password,
        });
        var content = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("VALIDATION_ERROR", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangePasswordRejectsShortPasswordAtModelValidation()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        await AuthenticateAsync(client);

        var response = await client.PostAsJsonAsync("/api/v1/auth/change-password", new
        {
            currentPassword = Password,
            newPassword = "short",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RefreshRotatesTheRefreshToken()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        var login = await LoginAsync(client, Password);

        var firstRefresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        var replay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        using var document = JsonDocument.Parse(await firstRefresh.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, firstRefresh.StatusCode);
        Assert.False(string.IsNullOrEmpty(document.RootElement.GetProperty("accessToken").GetString()));
        Assert.NotEqual(login.RefreshToken, document.RootElement.GetProperty("refreshToken").GetString() ?? string.Empty);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task LogoutRevokesTheRefreshToken()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        var login = await LoginAsync(client, Password);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var logout = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = login.RefreshToken });
        var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task RefreshWithUnknownTokenReturnsStableCode()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "unknown-token" });
        var content = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("AUTH_REFRESH_INVALID", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangePasswordRevokesExistingRefreshTokens()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        var login = await LoginAsync(client, Password);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var change = await client.PostAsJsonAsync("/api/v1/auth/change-password", new
        {
            currentPassword = Password,
            newPassword = NewPassword,
        });
        var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });

        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    private static async Task<(string AccessToken, string RefreshToken)> LoginAsync(HttpClient client, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = Email, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var accessToken = root.GetProperty("accessToken").GetString();
        var refreshToken = root.GetProperty("refreshToken").GetString();
        Assert.False(string.IsNullOrEmpty(accessToken));
        Assert.False(string.IsNullOrEmpty(refreshToken));
        return (accessToken!, refreshToken!);
    }

    private static async Task AuthenticateAsync(HttpClient client)
    {
        var login = await LoginAsync(client, Password);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
    }

    private static async Task<HttpStatusCode> LoginStatusAsync(HttpClient client, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = Email, password });
        return response.StatusCode;
    }

    private static async Task CreateMemberAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync("Member"))
        {
            Assert.True((await roleManager.CreateAsync(new IdentityRole("Member"))).Succeeded);
        }

        var user = new ApplicationUser
        {
            UserName = Email,
            Email = Email,
            EmailConfirmed = true,
            AccountStatus = "Active",
        };

        Assert.True((await userManager.CreateAsync(user, Password)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, "Member")).Succeeded);
    }

    [Fact]
    public async Task ForgotPasswordAcceptsKnownAndUnknownAddresses()
    {
        var sender = new RecordingEmailSender();
        using var factory = CreateFactory(sender);
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);

        var known = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = Email });
        var unknown = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = "missing@example.test" });

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Single(sender.Messages);
    }

    [Fact]
    public async Task ResetPasswordFlowIssuesAWorkingPassword()
    {
        var sender = new RecordingEmailSender();
        using var factory = CreateFactory(sender);
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = Email });
        var token = RecordingEmailSender.ExtractToken(Assert.Single(sender.Messages).Body);

        var reset = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email = Email,
            token,
            newPassword = NewPassword,
        });
        var replay = await client.PostAsJsonAsync("/api/v1/auth/reset-password", new
        {
            email = Email,
            token,
            newPassword = "ThirdPassword789",
        });
        var oldLogin = await LoginStatusAsync(client, Password);
        var newLogin = await LoginStatusAsync(client, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin);
        Assert.Equal(HttpStatusCode.OK, newLogin);
    }

    [Fact]
    public async Task ForgotPasswordIsRateLimited()
    {
        using var factory = CreateFactory(recoveryPermitLimit: 2);
        using var client = factory.CreateClient();

        var first = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = "a@example.test" });
        var second = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = "b@example.test" });
        var third = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = "c@example.test" });

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    [Fact]
    public async Task ResetPasswordWithTheEmailCodeIssuesAWorkingPassword()
    {
        var sender = new RecordingEmailSender();
        using var factory = CreateFactory(sender);
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);
        await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new { email = Email });
        var code = RecordingEmailSender.ExtractCode(Assert.Single(sender.Messages).Body);

        var reset = await client.PostAsJsonAsync("/api/v1/auth/reset-password/code", new
        {
            email = Email,
            code,
            newPassword = NewPassword,
        });
        var replay = await client.PostAsJsonAsync("/api/v1/auth/reset-password/code", new
        {
            email = Email,
            code,
            newPassword = "FourthPassword789",
        });
        var oldLogin = await LoginStatusAsync(client, Password);
        var newLogin = await LoginStatusAsync(client, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin);
        Assert.Equal(HttpStatusCode.OK, newLogin);
    }

    [Fact]
    public async Task LoginIsRateLimited()
    {
        using var factory = CreateFactory(loginPermitLimit: 2);
        using var client = factory.CreateClient();
        await CreateMemberAsync(factory);

        var first = await LoginStatusAsync(client, Password);
        var second = await LoginStatusAsync(client, Password);
        var third = await LoginStatusAsync(client, Password);

        Assert.Equal(HttpStatusCode.OK, first);
        Assert.Equal(HttpStatusCode.OK, second);
        Assert.Equal(HttpStatusCode.TooManyRequests, third);
    }

    private static WebApplicationFactory<Program> CreateFactory(
        IEmailSender? emailSender = null,
        int? loginPermitLimit = null,
        int? recoveryPermitLimit = null)
    {
        var databaseName = Guid.NewGuid().ToString("N");

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder
                    .UseEnvironment("Development")
                .UseSetting("Api:LegacyResponses", "true")
                    .UseSetting("Seed:Enabled", "false")
                    .UseSetting("ConnectionStrings:SportsCenterManagement", "Server=.;Database=SportsCenterManagement;Integrated Security=True;TrustServerCertificate=True")
                    .UseSetting("Jwt:Issuer", Issuer)
                    .UseSetting("Jwt:Audience", Audience)
                    .UseSetting("Jwt:SigningKey", SigningKey);

                if (loginPermitLimit is not null)
                {
                    builder.UseSetting(
                        "RateLimiting:LoginPermitLimit",
                        loginPermitLimit.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (recoveryPermitLimit is not null)
                {
                    builder.UseSetting(
                        "RateLimiting:RecoveryPermitLimit",
                        recoveryPermitLimit.Value.ToString(CultureInfo.InvariantCulture));
                }

                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IDbContextOptionsConfiguration<SportsCenterDbContext>>();
                    services.RemoveAll<DbContextOptions<SportsCenterDbContext>>();
                    services.AddDbContext<SportsCenterDbContext>(options => options.UseInMemoryDatabase(databaseName));

                    if (emailSender is not null)
                    {
                        services.RemoveAll<IEmailSender>();
                        services.AddSingleton(emailSender);
                    }
                });
            });
    }
}
