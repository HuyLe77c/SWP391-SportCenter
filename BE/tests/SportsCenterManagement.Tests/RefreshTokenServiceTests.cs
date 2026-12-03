using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class RefreshTokenServiceTests
{
    [Fact]
    public async Task RotateRejectsAndRemovesAnExpiredToken()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<RefreshTokenService>();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var issued = await service.IssueAsync("user-1");
        var stored = await db.UserTokens.SingleAsync();
        stored.Value = DateTimeOffset.UtcNow.AddDays(-1).ToString("O", CultureInfo.InvariantCulture);
        await db.SaveChangesAsync();

        var rotated = await service.RotateAsync(issued.Token);

        Assert.Null(rotated);
        Assert.Equal(0, await db.UserTokens.CountAsync());
    }

    [Fact]
    public async Task RevokeAllRemovesOnlyTheGivenUsersTokens()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<RefreshTokenService>();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        await service.IssueAsync("user-1");
        await service.IssueAsync("user-2");

        await service.RevokeAllAsync("user-1");

        var remaining = await db.UserTokens.SingleAsync();
        Assert.Equal("user-2", remaining.UserId);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString("N")));
        services
            .AddIdentityCore<ApplicationUser>()
            .AddRoles<Microsoft.AspNetCore.Identity.IdentityRole>()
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
        return services.BuildServiceProvider();
    }
}
