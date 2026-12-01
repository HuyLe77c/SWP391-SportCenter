using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class IdentityAccountServiceTests
{
    private const string Password = "AccountPassword123!";

    [Fact]
    public async Task LockMarksTheAccountAndRevokesItsSessions()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "manager@example.test", "CenterManager");
        var target = await CreateUserAsync(provider, "target@example.test", "Member");
        await provider.GetRequiredService<RefreshTokenService>().IssueAsync(target.Id);
        var service = provider.GetRequiredService<IAccountService>();

        var result = await service.LockAsync(target.Id, "Policy violation", manager.Id, "203.0.113.5");

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var updated = await userManager.FindByIdAsync(target.Id);
        var audit = await db.ChangeHistory.SingleAsync();

        Assert.True(result.Succeeded);
        Assert.NotNull(updated);
        Assert.Equal("Locked", updated.AccountStatus);
        Assert.Equal(0, await db.UserTokens.CountAsync());
        Assert.Equal("LockAccount", audit.Action);
        Assert.Equal(manager.Id, audit.UserId);
        Assert.Equal("203.0.113.5", audit.IpAddress);
        Assert.Equal("Policy violation", audit.Reason);
    }

    [Fact]
    public async Task LockingOwnAccountIsRejected()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "self-lock@example.test", "CenterManager");
        var service = provider.GetRequiredService<IAccountService>();

        var result = await service.LockAsync(manager.Id, null, manager.Id, null);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.SelfOperationForbidden, result.ErrorCode);
    }

    [Fact]
    public async Task UnlockRestoresActiveStatusAndClearsFailures()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "unlock-manager@example.test", "CenterManager");
        var target = await CreateUserAsync(provider, "unlock-target@example.test", "Member");
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        target.AccountStatus = "Locked";
        target.LockoutEnd = DateTimeOffset.UtcNow.AddDays(30);
        target.AccessFailedCount = 3;
        Assert.True((await userManager.UpdateAsync(target)).Succeeded);
        var service = provider.GetRequiredService<IAccountService>();

        var result = await service.UnlockAsync(target.Id, manager.Id, null);

        var updated = await userManager.FindByIdAsync(target.Id);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        Assert.True(result.Succeeded);
        Assert.NotNull(updated);
        Assert.Equal("Active", updated.AccountStatus);
        Assert.Null(updated.LockoutEnd);
        Assert.Equal(0, updated.AccessFailedCount);
        Assert.Equal("UnlockAccount", (await db.ChangeHistory.SingleAsync()).Action);
    }

    [Fact]
    public async Task ReplaceRolesUpdatesMembershipAndRevokesSessions()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "roles-manager@example.test", "CenterManager");
        var target = await CreateUserAsync(provider, "roles-target@example.test", "Member");
        await provider.GetRequiredService<RefreshTokenService>().IssueAsync(target.Id);
        var service = provider.GetRequiredService<IAccountService>();
        string[] coachRoles = ["Coach"];

        var result = await service.ReplaceRolesAsync(target.Id, coachRoles, manager.Id, null);

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var updated = await userManager.FindByIdAsync(target.Id);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var roles = await userManager.GetRolesAsync(updated!);
        var audit = await db.ChangeHistory.SingleAsync();

        Assert.True(result.Succeeded);
        Assert.Equal("Coach", Assert.Single(roles));
        Assert.Equal(0, await db.UserTokens.CountAsync());
        Assert.Equal("AssignRoles", audit.Action);
        Assert.Contains("Member", audit.BeforeJson ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("Coach", audit.AfterJson ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReplaceRolesRejectsUnknownRoles()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "unknown-role-manager@example.test", "CenterManager");
        var target = await CreateUserAsync(provider, "unknown-role-target@example.test", "Member");
        var service = provider.GetRequiredService<IAccountService>();
        string[] unknownRoles = ["Administrator"];

        var result = await service.ReplaceRolesAsync(target.Id, unknownRoles, manager.Id, null);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task ChangingOwnRolesIsRejected()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "self-roles@example.test", "CenterManager");
        var service = provider.GetRequiredService<IAccountService>();
        string[] coachRoles = ["Coach"];

        var result = await service.ReplaceRolesAsync(manager.Id, coachRoles, manager.Id, null);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.SelfOperationForbidden, result.ErrorCode);
    }

    [Fact]
    public async Task AccountOwnerCanRevokeTheirOwnSessions()
    {
        await using var provider = BuildProvider();
        var user = await CreateUserAsync(provider, "self-revoke@example.test", "Member");
        await provider.GetRequiredService<RefreshTokenService>().IssueAsync(user.Id);
        var service = provider.GetRequiredService<IAccountService>();

        var result = await service.RevokeSessionsAsync(user.Id, user.Id, null);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        Assert.True(result.Succeeded);
        Assert.Equal(0, await db.UserTokens.CountAsync());
        Assert.Equal("RevokeSessions", (await db.ChangeHistory.SingleAsync()).Action);
    }

    [Fact]
    public async Task UnknownAccountIsReportedAsNotFound()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "missing-manager@example.test", "CenterManager");
        var service = provider.GetRequiredService<IAccountService>();

        var result = await service.LockAsync(Guid.NewGuid().ToString(), null, manager.Id, null);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.AccountNotFound, result.ErrorCode);
    }

    [Fact]
    public async Task LockingTheLastActiveManagerIsRejected()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "last-manager@example.test", "CenterManager");
        var actor = await CreateUserAsync(provider, "last-actor@example.test", "Receptionist");
        var service = provider.GetRequiredService<IAccountService>();

        var result = await service.LockAsync(manager.Id, null, actor.Id, null);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task RemovingTheLastManagerRoleIsRejected()
    {
        await using var provider = BuildProvider();
        var manager = await CreateUserAsync(provider, "last-role-manager@example.test", "CenterManager");
        var actor = await CreateUserAsync(provider, "last-role-actor@example.test", "Receptionist");
        var service = provider.GetRequiredService<IAccountService>();
        string[] coachRoles = ["Coach"];

        var result = await service.ReplaceRolesAsync(manager.Id, coachRoles, actor.Id, null);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.ValidationError, result.ErrorCode);
    }

    private static async Task<ApplicationUser> CreateUserAsync(
        ServiceProvider provider,
        string email,
        string role)
    {
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roleManager.RoleExistsAsync(role))
        {
            Assert.True((await roleManager.CreateAsync(new IdentityRole(role))).Succeeded);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(user, Password)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded);
        return user;
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString("N")));
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<SportsCenterDbContext>();
        services.AddSingleton<IOptions<JwtOptions>>(Options.Create(new JwtOptions
        {
            Issuer = "sports-center-api",
            Audience = "sports-center-client",
            SigningKey = "test-signing-key-must-have-at-least-thirty-two-bytes",
            AccessTokenMinutes = 60,
            RefreshTokenDays = 7,
        }));
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<AuditWriter>();
        services.AddScoped<IAccountService, IdentityAccountService>();
        return services.BuildServiceProvider();
    }
}
