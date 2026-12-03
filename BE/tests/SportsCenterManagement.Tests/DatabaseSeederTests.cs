using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Persistence.Seed;

namespace SportsCenterManagement.Tests;

public sealed class DatabaseSeederTests
{
    private const string AdminEmail = "admin@example.test";
    private const string AdminPassword = "InitialAdminPass123!";

    [Fact]
    public async Task SeedsAllBusinessRolesAndTheFirstCenterManager()
    {
        await using var provider = BuildProvider(EnabledSeed());
        var seeder = provider.GetRequiredService<DatabaseSeeder>();

        await seeder.SeedAsync();

        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in DatabaseSeeder.BusinessRoles)
        {
            Assert.True(await roleManager.RoleExistsAsync(role), $"Role '{role}' was not seeded.");
        }

        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await userManager.FindByEmailAsync(AdminEmail);

        Assert.NotNull(admin);
        Assert.True(admin.EmailConfirmed);
        Assert.Equal("Active", admin.AccountStatus);
        Assert.True(await userManager.IsInRoleAsync(admin, "CenterManager"));
        Assert.True(await userManager.CheckPasswordAsync(admin, AdminPassword));
    }

    [Fact]
    public async Task RunningTwiceDoesNotDuplicateRolesOrTheAdministrator()
    {
        await using var provider = BuildProvider(EnabledSeed());
        var seeder = provider.GetRequiredService<DatabaseSeeder>();

        await seeder.SeedAsync();
        await seeder.SeedAsync();

        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();

        Assert.Equal(DatabaseSeeder.BusinessRoles.Length, await roleManager.Roles.CountAsync());
        Assert.Equal(1, await userManager.Users.CountAsync());
    }

    [Fact]
    public async Task ExistingAdministratorKeepsPasswordAndReceivesCenterManagerRole()
    {
        await using var provider = BuildProvider(EnabledSeed());
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = new ApplicationUser
        {
            UserName = AdminEmail,
            Email = AdminEmail,
            EmailConfirmed = true,
            AccountStatus = "Active",
        };
        Assert.True((await userManager.CreateAsync(existing, "ExistingAdminPass123!")).Succeeded);
        var seeder = provider.GetRequiredService<DatabaseSeeder>();

        await seeder.SeedAsync();

        var admin = await userManager.FindByEmailAsync(AdminEmail);
        Assert.NotNull(admin);
        Assert.Equal(1, await userManager.Users.CountAsync());
        Assert.True(await userManager.CheckPasswordAsync(admin, "ExistingAdminPass123!"));
        Assert.False(await userManager.CheckPasswordAsync(admin, AdminPassword));
        Assert.True(await userManager.IsInRoleAsync(admin, "CenterManager"));
    }

    [Fact]
    public async Task DisabledSeedDoesNotCreateRolesOrUsers()
    {
        await using var provider = BuildProvider(new SeedOptions { Enabled = false });
        var seeder = provider.GetRequiredService<DatabaseSeeder>();

        await seeder.SeedAsync();

        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();

        Assert.Equal(0, await roleManager.Roles.CountAsync());
        Assert.Equal(0, await userManager.Users.CountAsync());
    }

    [Fact]
    public async Task EnabledSeedWithoutCredentialsFailsLoudly()
    {
        await using var provider = BuildProvider(new SeedOptions { Enabled = true, AdminEmail = AdminEmail });
        var seeder = provider.GetRequiredService<DatabaseSeeder>();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => seeder.SeedAsync());

        Assert.Contains("Seed:AdminPassword", exception.Message, StringComparison.Ordinal);
    }

    private static SeedOptions EnabledSeed() => new()
    {
        Enabled = true,
        AdminEmail = AdminEmail,
        AdminPassword = AdminPassword,
    };

    private static ServiceProvider BuildProvider(SeedOptions seedOptions)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString("N")));
        services
            .AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddSignInManager()
            .AddEntityFrameworkStores<SportsCenterDbContext>();
        services.AddSingleton<IOptions<SeedOptions>>(Options.Create(seedOptions));
        services.AddScoped<DatabaseSeeder>();
        return services.BuildServiceProvider();
    }
}
