using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Support;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Persistence.Seed;

namespace SportsCenterManagement.Tests;

public sealed class P0BugFixesTests
{
    [Fact]
    public void MembershipRangeAttributesWorkUnderVietnameseCulture()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var viCulture = new CultureInfo("vi-VN");
            CultureInfo.CurrentCulture = viCulture;
            CultureInfo.CurrentUICulture = viCulture;

            var purchase = new PurchaseMembershipRequest { PlanId = Guid.NewGuid(), ReceivedAmount = 100000m };
            var renew = new RenewMembershipRequest { PlanId = Guid.NewGuid(), ReceivedAmount = 100000m };

            Assert.True(Validator.TryValidateObject(purchase, new ValidationContext(purchase), [], true));
            Assert.True(Validator.TryValidateObject(renew, new ValidationContext(renew), [], true));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    [Fact]
    public async Task DatabaseSeederCreatesActiveEmployeeForSeededCenterManager()
    {
        using var factory = TestApiFactory.Create();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var seeder = new DatabaseSeeder(
            db,
            roleManager,
            userManager,
            Options.Create(new SeedOptions
            {
                Enabled = true,
                AdminEmail = "seeded-manager@example.test",
                AdminPassword = TestApiFactory.Password,
            }),
            NullLogger<DatabaseSeeder>.Instance);

        await seeder.SeedAsync();

        var admin = await userManager.FindByEmailAsync("seeded-manager@example.test");
        Assert.NotNull(admin);
        var employee = await db.Employees.SingleOrDefaultAsync(x => x.UserId == admin.Id);
        Assert.NotNull(employee);
        Assert.Equal("Active", employee.Status);
    }

    [Fact]
    public async Task StaffCanCreateSupportRequestOnBehalfOfMember()
    {
        using var factory = TestApiFactory.Create();
        var receptionUser = await TestApiFactory.CreateUserAsync(factory, "bug06-reception@example.test", BusinessRoles.Receptionist);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "bug06-member@example.test", BusinessRoles.Member);
        var memberId = await TestApiFactory.CreateMemberAsync(factory, memberUser.Id, "Nguyen Van Khach");

        using var receptionClient = await TestApiFactory.ClientForAsync(factory, receptionUser.Email!, TestApiFactory.Password);
        var response = await receptionClient.PostAsJsonAsync("/api/v1/support-requests", new
        {
            memberId,
            category = "Other",
            subject = "Ho tro tai quay le tan",
            description = "Khach hang yeu cau cap nhat thong tin tap luyen.",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<SupportRequestResponse>();
        Assert.NotNull(created);
        Assert.Equal(memberId, created.MemberId);
        Assert.Equal("Nguyen Van Khach", created.MemberName);
    }

    [Fact]
    public async Task MemberCanUpdateOwnProfileWithoutModuleForbidden()
    {
        using var factory = TestApiFactory.Create();
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "bug10-member@example.test", BusinessRoles.Member);
        var memberId = await TestApiFactory.CreateMemberAsync(factory, memberUser.Id, "Old Member Name");

        using var memberClient = await TestApiFactory.ClientForAsync(factory, memberUser.Email!, TestApiFactory.Password);
        var response = await memberClient.PatchAsJsonAsync($"/api/v1/members/{memberId}", new
        {
            address = "123 Le Loi, Quan 1",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<MemberResponse>();
        Assert.NotNull(updated);
        Assert.Equal("123 Le Loi, Quan 1", updated.Address);
    }
}

