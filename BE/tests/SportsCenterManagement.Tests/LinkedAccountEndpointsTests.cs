using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public class LinkedAccountEndpointsTests
{
    protected virtual Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory()
        => TestApiFactory.Create();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MemberProvisioningWithoutPasswordKeepsSetupEmailFlow(bool sendEmptyObject)
    {
        var sender = new RecordingEmailSender();
        using var factory = CreateFactory().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IEmailSender>(sender)));
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var created = await admin.PostAsJsonAsync("/api/v1/members", new { fullName = "Email setup member", email = "setup@example.test", phoneNumber = "0902223333" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<MemberResponse>())!.MemberId;
        var response = sendEmptyObject
            ? await admin.PostAsJsonAsync($"/api/v1/members/{id}/account", new { })
            : await admin.PostAsync($"/api/v1/members/{id}/account", null);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var email = Assert.Single(sender.Messages);
        Assert.Equal("setup@example.test", email.To);
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await manager.FindByEmailAsync(email.To))!;
        var reset = await manager.ResetPasswordAsync(user, RecordingEmailSender.ExtractToken(email.Body), TestApiFactory.Password);
        Assert.True(reset.Succeeded);
        using var client = await TestApiFactory.ClientForAsync(factory, email.To, TestApiFactory.Password);
    }

    [Fact]
    public async Task UpdatingMemberContactChangesLoginAndAllIdentityContactFields()
    {
        using var factory = CreateFactory();
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        var user = await TestApiFactory.CreateUserAsync(factory, "old@example.test", "Member");
        var id = await TestApiFactory.CreateMemberAsync(factory, user.Id, "Contact synchronization");
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var response = await admin.PatchAsJsonAsync($"/api/v1/members/{id}", new { email = "new@example.test", phoneNumber = "+84 90 222 3333" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var updated = await db.Users.SingleAsync(x => x.Id == user.Id);
        Assert.Equal("new@example.test", updated.Email);
        Assert.Equal("NEW@EXAMPLE.TEST", updated.NormalizedEmail);
        Assert.Equal("new@example.test", updated.UserName);
        Assert.Equal("NEW@EXAMPLE.TEST", updated.NormalizedUserName);
        Assert.Equal("0902223333", updated.PhoneNumber);
        using var client = factory.CreateClient();
        var oldLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = "old@example.test", password = TestApiFactory.Password });
        var newLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = "new@example.test", password = TestApiFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task DuplicateEmailDoesNotSaveEitherMemberOrUserChanges()
    {
        using var factory = CreateFactory();
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        var user = await TestApiFactory.CreateUserAsync(factory, "original@example.test", "Member");
        await TestApiFactory.CreateUserAsync(factory, "taken@example.test", "Coach");
        var id = await TestApiFactory.CreateMemberAsync(factory, user.Id, "Original name");
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var response = await admin.PatchAsJsonAsync($"/api/v1/members/{id}", new { fullName = "Changed name", email = "taken@example.test", phoneNumber = "0902223333" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(MemberErrorCodes.AlreadyExists, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal("original@example.test", (await db.Users.SingleAsync(x => x.Id == user.Id)).Email);
        var member = await db.Members.SingleAsync(x => x.MemberId == id);
        Assert.Equal("Original name", member.FullName);
        Assert.Equal("0901234567", member.PhoneNumber);
    }

    [Theory]
    [InlineData("CenterManager")]
    [InlineData("centermanager")]
    public async Task ManagerCannotCreateAnotherManager(string role)
    {
        using var factory = CreateFactory();
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var response = await admin.PostAsJsonAsync("/api/v1/employees", new { fullName = "Forbidden manager", email = "extra@example.test", phoneNumber = "0902223333", position = "Manager", role });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(EmployeeErrorCodes.Forbidden, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await db.Employees.ToListAsync());
        Assert.Single(await db.Users.ToListAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ManagerCannotChangeManagerRolesOrPromoteAnotherUser(bool targetIsManager)
    {
        using var factory = CreateFactory();
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        var role = targetIsManager ? "CenterManager" : "Member";
        var target = await TestApiFactory.CreateUserAsync(factory, "target@example.test", role);
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var response = await admin.PutAsJsonAsync($"/api/v1/users/{target.Id}/roles", new { roles = new[] { targetIsManager ? "Coach" : "CenterManager" } });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("AUTH_FORBIDDEN", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal(role, Assert.Single(await manager.GetRolesAsync((await manager.FindByIdAsync(target.Id))!)));
    }

    [Fact]
    public async Task ManagerCannotLockOrTerminateAnotherManagerOrBlockItsMemberProfile()
    {
        using var factory = CreateFactory();
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        var target = await TestApiFactory.CreateUserAsync(factory, "target@example.test", "CenterManager");
        var memberId = await TestApiFactory.CreateMemberAsync(factory, target.Id, "Manager member profile");
        var employeeId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Employees.Add(new Employee { EmployeeId = employeeId, UserId = target.Id, EmployeeNumber = "MANAGER-TARGET", FullName = "Target manager", PhoneNumber = "0902223333", Email = target.Email!, Position = "Manager", Status = "Active" });
            await db.SaveChangesAsync();
        }
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var locked = await admin.PostAsJsonAsync($"/api/v1/users/{target.Id}/lock", new { reason = "Attempt" });
        var terminated = await admin.PostAsJsonAsync($"/api/v1/employees/{employeeId}/terminate", new { status = "Terminated", reason = "Attempt" });
        var blocked = await admin.PostAsJsonAsync($"/api/v1/members/{memberId}/block", new { reason = "Attempt" });
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, terminated.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        using var verification = factory.Services.CreateScope();
        var verifyDb = verification.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal("Active", (await verifyDb.Users.SingleAsync(x => x.Id == target.Id)).AccountStatus);
        Assert.Equal("Active", (await verifyDb.Employees.SingleAsync()).Status);
        Assert.Equal("Active", (await verifyDb.Members.SingleAsync()).Status);
    }

    [Theory]
    [InlineData("Coach")]
    [InlineData("Receptionist")]
    public async Task EmployeeCanLoginWithAdminSuppliedPassword(string role)
    {
        using var factory = CreateFactory();
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var response = await admin.PostAsJsonAsync("/api/v1/employees", new { fullName = "New employee", email = "new@example.test", phoneNumber = "0902223333", position = role, role, password = TestApiFactory.Password });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var client = await TestApiFactory.ClientForAsync(factory, "new@example.test", TestApiFactory.Password);
        Assert.DoesNotContain(TestApiFactory.Password, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("weak")]
    public async Task WeakEmployeePasswordCreatesNoUserOrProfile(string password)
    {
        using var factory = CreateFactory();
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var response = await admin.PostAsJsonAsync("/api/v1/employees", new { fullName = "Invalid employee", email = "new@example.test", phoneNumber = "0902223333", position = "Coach", role = "Coach", password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Single(await db.Users.ToListAsync());
        Assert.Empty(await db.Employees.ToListAsync());
    }

    [Fact]
    public async Task MemberProvisioningAcceptsPasswordAndStatusOperationsControlLogin()
    {
        using var factory = CreateFactory();
        await TestApiFactory.CreateUserAsync(factory, "admin@example.test", "CenterManager");
        using var admin = await TestApiFactory.ClientForAsync(factory, "admin@example.test", TestApiFactory.Password);
        var created = await admin.PostAsJsonAsync("/api/v1/members", new { fullName = "New member", email = "new@example.test", phoneNumber = "0902223333" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var member = (await created.Content.ReadFromJsonAsync<MemberResponse>())!;
        var provisioned = await admin.PostAsJsonAsync($"/api/v1/members/{member.MemberId}/account", new { password = TestApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, provisioned.StatusCode);
        using var client = await TestApiFactory.ClientForAsync(factory, "new@example.test", TestApiFactory.Password);
        var blocked = await admin.PostAsJsonAsync($"/api/v1/members/{member.MemberId}/block", new { reason = "Status synchronization" });
        Assert.Equal(HttpStatusCode.NoContent, blocked.StatusCode);
        var blockedLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = "new@example.test", password = TestApiFactory.Password });
        Assert.Equal(HttpStatusCode.Forbidden, blockedLogin.StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var linked = await db.Users.SingleAsync(x => x.Email == "new@example.test");
            Assert.True(linked.EmailConfirmed);
            Assert.Equal("Locked", linked.AccountStatus);
            Assert.Empty(await db.UserTokens.Where(x => x.UserId == linked.Id).ToListAsync());
        }
        var activated = await admin.PostAsync($"/api/v1/members/{member.MemberId}/activate", null);
        Assert.Equal(HttpStatusCode.NoContent, activated.StatusCode);
        var activeLogin = await client.PostAsJsonAsync("/api/v1/auth/login", new { login = "new@example.test", password = TestApiFactory.Password });
        Assert.Equal(HttpStatusCode.OK, activeLogin.StatusCode);
    }
}
