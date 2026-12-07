using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class MembershipsEndpointsTests
{
    private const string ManagerEmail = "plan-manager@example.test";

    [Fact]
    public async Task ManagerCreatesPlanMemberAndMembership()
    {
        using var factory = TestApiFactory.Create();
        var manager = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var client = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var planResponse = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Monthly Unlimited",
            price = 800000,
            durationValue = 1,
            durationUnit = "Month",
            benefits = new[] { new { type = "GroupClass", isUnlimited = true } },
        });
        Assert.True(
            planResponse.IsSuccessStatusCode,
            await planResponse.Content.ReadAsStringAsync());
        var plan = await planResponse.Content.ReadFromJsonAsync<PlanResponse>();
        var memberResponse = await client.PostAsJsonAsync("/api/v1/members", new
        {
            fullName = "Buyer",
            phoneNumber = "0901234567",
        });
        Assert.True(
            memberResponse.IsSuccessStatusCode,
            await memberResponse.Content.ReadAsStringAsync());
        var member = await memberResponse.Content.ReadFromJsonAsync<MemberResponse>();
        var receiverId = await AddEmployeeAsync(factory, manager.Id);

        var purchase = await client.PostCashMembershipAsync($"/api/v1/members/{member!.MemberId}/memberships", new
        {
            planId = plan!.PlanId,
            receivedAmount = plan!.Price, receivedByEmployeeId = receiverId,
        });
        var membership = await purchase.Content.ReadFromJsonAsync<MembershipResponse>();

        Assert.Equal(HttpStatusCode.Created, planResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, memberResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, purchase.StatusCode);
        Assert.Equal("Active", membership!.Status);
        Assert.True(membership.EndAt > membership.StartAt);

        var list = await client.GetFromJsonAsync<MembershipListResponse>(
            $"/api/v1/members/{member.MemberId}/memberships");
        var entitlement = await client.GetFromJsonAsync<EntitlementResponse>(
            $"/api/v1/members/{member.MemberId}/entitlement?benefitType=GroupClass");
        var detail = await client.GetFromJsonAsync<MembershipResponse>(
            $"/api/v1/memberships/{membership.MembershipId}");

        Assert.Equal(1, list!.TotalCount);
        Assert.True(entitlement!.Allowed);
        Assert.Equal(membership.MembershipId, detail!.MembershipId);
    }

    [Fact]
    public async Task MembersCannotSeeAnotherMembership()
    {
        using var factory = TestApiFactory.Create();
        var manager = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var buyerUser = await TestApiFactory.CreateUserAsync(factory, "buyer@example.test", "Member");
        var otherUser = await TestApiFactory.CreateUserAsync(factory, "other-buyer@example.test", "Member");
        using var client = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var plan = await CreatePlanAsync(client);
        var buyer = await CreateMemberAsync(client, "0901111111", buyerUser.Id);
        var receiverId = await AddEmployeeAsync(factory, manager.Id);
        await client.PostCashMembershipAsync($"/api/v1/members/{buyer.MemberId}/memberships", new
        {
            planId = plan.PlanId,
            receivedAmount = plan!.Price, receivedByEmployeeId = receiverId,
        });

        using var buyerClient = await TestApiFactory.ClientForAsync(factory, "buyer@example.test", TestApiFactory.Password);
        using var otherClient = await TestApiFactory.ClientForAsync(factory, "other-buyer@example.test", TestApiFactory.Password);

        var own = await buyerClient.GetAsync($"/api/v1/members/{buyer.MemberId}/memberships");
        var foreign = await otherClient.GetAsync($"/api/v1/members/{buyer.MemberId}/memberships");
        var foreignDetail = await otherClient.GetAsync($"/api/v1/members/{buyer.MemberId}/entitlement");

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignDetail.StatusCode);
        Assert.NotNull(otherUser);
    }

    [Fact]
    public async Task OnlyStaffManagePlansAndPurchases()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "plan-coach@example.test", "Coach");
        await TestApiFactory.CreateUserAsync(factory, "plan-receptionist@example.test", "Receptionist");
        using var coach = await TestApiFactory.ClientForAsync(factory, "plan-coach@example.test", TestApiFactory.Password);
        using var receptionist = await TestApiFactory.ClientForAsync(
            factory,
            "plan-receptionist@example.test",
            TestApiFactory.Password);

        var coachPlan = await coach.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Coach Plan",
            price = 100000,
            durationValue = 1,
            durationUnit = "Month",
        });
        var receptionistCreate = await receptionist.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Reception Plan",
            price = 100000,
            durationValue = 1,
            durationUnit = "Month",
        });

        Assert.Equal(HttpStatusCode.Forbidden, coachPlan.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receptionistCreate.StatusCode);
        var plans = await coach.GetAsync("/api/v1/plans");
        Assert.Equal(HttpStatusCode.OK, plans.StatusCode);
    }

    [Fact]
    public async Task InvalidPlanAndInactivePurchaseAreRejected()
    {
        using var factory = TestApiFactory.Create();
        var manager = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var client = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var invalid = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Weekly",
            price = 100000,
            durationValue = 1,
            durationUnit = "Week",
        });
        var planResponse = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Hidden",
            price = 100000,
            durationValue = 1,
            durationUnit = "Month",
            isActive = false,
        });
        var plan = await planResponse.Content.ReadFromJsonAsync<PlanResponse>();
        var member = await CreateMemberAsync(client, "0902222222", null);
        var receiverId = await AddEmployeeAsync(factory, manager.Id);

        var purchase = await client.PostCashMembershipAsync($"/api/v1/members/{member.MemberId}/memberships", new
        {
            planId = plan!.PlanId,
            receivedAmount = plan!.Price, receivedByEmployeeId = receiverId,
        });

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, purchase.StatusCode);
    }

    [Fact]
    public async Task MembershipLifecycleNeedsStaffAndKnownMembership()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        await TestApiFactory.CreateUserAsync(factory, "lifecycle-coach@example.test", "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, "lifecycle-coach@example.test", TestApiFactory.Password);
        var unknownId = Guid.NewGuid();

        var unknown = await manager.PostAsJsonAsync($"/api/v1/memberships/{unknownId}/pause", new
        {
            pauseStartAt = DateTime.UtcNow,
            pauseEndAt = DateTime.UtcNow.AddDays(3),
            reason = "Injury",
        });
        var coachPause = await coach.PostAsJsonAsync($"/api/v1/memberships/{unknownId}/resume", new { });
        var coachCancel = await coach.PostAsJsonAsync($"/api/v1/memberships/{unknownId}/cancel", new
        {
            reason = "Not allowed",
        });

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, coachPause.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, coachCancel.StatusCode);
    }

    [Fact]
    public async Task StaffListMembershipsAndMembersReadTheirOwn()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "list-member@example.test", "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var member = await TestApiFactory.ClientForAsync(
            factory,
            "list-member@example.test",
            TestApiFactory.Password);

        var plan = await CreatePlanAsync(manager);
        var memberRecord = await CreateMemberAsync(manager, "0905555555", memberUser.Id);
        var receiverId = await AddEmployeeAsync(factory, managerUser.Id);
        var purchase = await manager.PostCashMembershipAsync(
            $"/api/v1/members/{memberRecord.MemberId}/memberships",
            new { planId = plan.PlanId, receivedAmount = plan!.Price, receivedByEmployeeId = receiverId });
        Assert.Equal(HttpStatusCode.Created, purchase.StatusCode);

        var all = await manager.GetFromJsonAsync<MembershipListResponse>("/api/v1/memberships");
        var filtered = await manager.GetFromJsonAsync<MembershipListResponse>(
            $"/api/v1/memberships?memberId={memberRecord.MemberId}&planId={plan.PlanId}&status=Active");
        var cancelled = await manager.GetFromJsonAsync<MembershipListResponse>(
            "/api/v1/memberships?status=Cancelled");
        var searched = await manager.GetFromJsonAsync<MembershipListResponse>(
            "/api/v1/memberships?search=0905555555");
        var secondPage = await manager.GetFromJsonAsync<MembershipListResponse>(
            "/api/v1/memberships?page=2&pageSize=1");
        var mine = await member.GetAsync("/api/v1/memberships/my");
        var mineBody = await mine.Content.ReadFromJsonAsync<MembershipListResponse>();
        var memberList = await member.GetAsync("/api/v1/memberships");
        var managerMine = await manager.GetAsync("/api/v1/memberships/my");

        Assert.NotNull(all);
        Assert.Single(all.Items);
        Assert.Equal(1, all.TotalCount);
        Assert.NotNull(filtered);
        Assert.Single(filtered.Items);
        Assert.NotNull(cancelled);
        Assert.Empty(cancelled.Items);
        Assert.NotNull(searched);
        Assert.Single(searched.Items);
        Assert.NotNull(secondPage);
        Assert.Empty(secondPage.Items);
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.NotNull(mineBody);
        Assert.Single(mineBody.Items);
        Assert.Equal(memberRecord.MemberId, mineBody.Items.Single().MemberId);
        Assert.Equal(HttpStatusCode.Forbidden, memberList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, managerMine.StatusCode);
    }

    private static async Task<PlanResponse> CreatePlanAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Monthly",
            price = 500000,
            durationValue = 1,
            durationUnit = "Month",
            benefits = new[] { new { type = "GroupClass", isUnlimited = true } },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var plan = await response.Content.ReadFromJsonAsync<PlanResponse>();
        Assert.NotNull(plan);
        return plan;
    }

    private static async Task<MemberResponse> CreateMemberAsync(
        HttpClient client,
        string phoneNumber,
        string? userId)
    {
        var response = await client.PostAsJsonAsync("/api/v1/members", new
        {
            fullName = "Member " + phoneNumber,
            phoneNumber,
            userId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var member = await response.Content.ReadFromJsonAsync<MemberResponse>();
        Assert.NotNull(member);
        return member;
    }

    private static async Task<Guid> AddEmployeeAsync(WebApplicationFactory<Program> factory, string userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var employee = new Employee
        {
            EmployeeId = Guid.NewGuid(),
            EmployeeNumber = $"EMP-CASH-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            UserId = userId,
            FullName = "Cashier",
            PhoneNumber = "0909999999",
            Email = "cashier@example.test",
            Position = "Receptionist",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        return employee.EmployeeId;
    }
}
