using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class LiveAccountAuthorizationTests
{
    [Theory]
    [InlineData("Locked")]
    [InlineData("Disabled")]
    [InlineData("Archived")]
    public async Task ExistingJwtCannotReadBusinessDataAfterAccountIsDisabled(string status)
    {
        using var factory=TestApiFactory.Create();
        var user=await TestApiFactory.CreateUserAsync(factory,"live.status@example.test",BusinessRoles.Member);
        var id=await TestApiFactory.CreateMemberAsync(factory,user.Id,"Live status synthetic");
        using var client=await TestApiFactory.ClientForAsync(factory,user.Email!,TestApiFactory.Password);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync($"/api/v1/members/{id}")).StatusCode);
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            (await db.Users.SingleAsync(x=>x.Id==user.Id)).AccountStatus=status;await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync($"/api/v1/members/{id}")).StatusCode);
    }

    [Fact]
    public async Task RevokedManagerRoleCannotBeUsedThroughAnOldJwt()
    {
        using var factory=TestApiFactory.Create();
        var user=await TestApiFactory.CreateUserAsync(factory,"live.role@example.test",BusinessRoles.CenterManager);
        using var client=await TestApiFactory.ClientForAsync(factory,user.Email!,TestApiFactory.Password);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/v1/members")).StatusCode);
        using(var scope=factory.Services.CreateScope())
        {
            var manager=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var actual=await manager.FindByIdAsync(user.Id);Assert.True((await manager.RemoveFromRoleAsync(actual!,BusinessRoles.CenterManager)).Succeeded);
        }
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/members")).StatusCode);
    }
}
