using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SportsCenterManagement.Application.Contracts.Auth;

namespace SportsCenterManagement.Tests;

public sealed class UsersEndpointsTests
{
    private const string ManagerEmail = "manager@example.test";
    private const string MemberEmail = "member@example.test";
    private static readonly string[] CoachRoles = ["Coach"];

    [Fact]
    public async Task ManagerLocksAnAccountAndItsSessionsStopWorking()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var target = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var memberClient = factory.CreateClient();
        var refreshToken = await TestApiFactory.LoginRefreshTokenAsync(memberClient, MemberEmail, TestApiFactory.Password);

        var lockResponse = await manager.PostAsJsonAsync(
            $"/api/v1/users/{target.Id}/lock",
            new { reason = "Policy violation" });
        var blockedLogin = await memberClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { login = MemberEmail, password = TestApiFactory.Password });
        var revokedRefresh = await memberClient.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, lockResponse.StatusCode);
        // Section 5.3 (AUTH-E03) and 25.1: a locked account is refused with AUTH_ACCOUNT_LOCKED.
        Assert.Equal(HttpStatusCode.Forbidden, blockedLogin.StatusCode);
        Assert.Contains(
            AuthErrorCodes.AccountLocked,
            await blockedLogin.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, revokedRefresh.StatusCode);
    }

    [Fact]
    public async Task MemberCannotLockAnotherAccount()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "Member");
        var target = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var client = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync($"/api/v1/users/{target.Id}/lock", new { reason = "test" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task LockingAnUnknownAccountReturnsNotFound()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var client = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync(
            $"/api/v1/users/{Guid.NewGuid()}/lock",
            new { reason = "test" });
        var content = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("AUTH_ACCOUNT_NOT_FOUND", content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManagerCannotLockTheirOwnAccount()
    {
        using var factory = TestApiFactory.Create();
        var manager = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var client = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await client.PostAsJsonAsync($"/api/v1/users/{manager.Id}/lock", new { reason = "test" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ManagerReplacesRolesAndTheNewRoleIsIssued()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var target = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var response = await manager.PutAsJsonAsync(
            $"/api/v1/users/{target.Id}/roles",
            new { roles = CoachRoles });

        using var memberClient = factory.CreateClient();
        var login = await memberClient.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { login = MemberEmail, password = TestApiFactory.Password });
        using var document = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var roles = document.RootElement.GetProperty("roles").EnumerateArray().Select(role => role.GetString()).ToArray();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Coach", Assert.Single(roles));
    }

    [Fact]
    public async Task AccountOwnerCanRevokeTheirOwnSessions()
    {
        using var factory = TestApiFactory.Create();
        var member = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var client = factory.CreateClient();
        var refreshToken = await TestApiFactory.LoginRefreshTokenAsync(client, MemberEmail, TestApiFactory.Password);
        using var shell = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var revoke = await shell.PostAsync($"/api/v1/users/{member.Id}/revoke-sessions", null);
        var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }
}
