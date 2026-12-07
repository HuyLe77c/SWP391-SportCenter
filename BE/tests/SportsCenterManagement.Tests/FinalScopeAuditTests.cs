using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class FinalScopeAuditTests
{
    [Fact]
    public async Task ReceptionistCannotLinkOrChangeManagerLoginThroughMemberProfile()
    {
        using var factory = TestApiFactory.Create();
        await AssertManagerContactProtectedAsync(factory);
    }

    internal static async Task AssertManagerContactProtectedAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        var manager = await TestApiFactory.CreateUserAsync(factory, "protected.manager@example.test", "CenterManager");
        await TestApiFactory.CreateUserAsync(factory, "desk.audit@example.test", "Receptionist");
        using var desk = await TestApiFactory.ClientForAsync(factory, "desk.audit@example.test", TestApiFactory.Password);
        var create = await desk.PostAsJsonAsync("/api/v1/members", new { fullName = "Manager link", phoneNumber = "0906667777", userId = manager.Id });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        var id = await TestApiFactory.CreateMemberAsync(factory, manager.Id, "Existing manager profile");
        var update = await desk.PatchAsJsonAsync($"/api/v1/members/{id}", new { email = "attacker@example.test", phoneNumber = "0905556666" });
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.Equal(manager.Email, (await scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>().Users.SingleAsync(x => x.Id == manager.Id)).Email);
    }
}
