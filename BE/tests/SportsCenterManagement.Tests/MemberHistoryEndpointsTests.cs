using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Contracts.Memberships;

namespace SportsCenterManagement.Tests;

public sealed class MemberHistoryEndpointsTests
{
    private const string ManagerEmail = "history-manager@example.test";
    private const string MemberEmail = "history-member@example.test";
    private const string OtherMemberEmail = "history-other@example.test";

    [Fact]
    public async Task ManagerReadsEveryHistoryGroupForOneMember()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var member = await CreateMemberWithMembershipAsync(factory, manager, memberUser.Id, "0901234567");

        var all = await manager.GetFromJsonAsync<MemberHistoryResponse>(
            $"/api/v1/members/{member.MemberId}/history");
        var memberships = await manager.GetFromJsonAsync<MemberHistoryResponse>(
            $"/api/v1/members/{member.MemberId}/history?group=memberships&page=1&pageSize=1");
        var payments = await manager.GetFromJsonAsync<MemberHistoryResponse>(
            $"/api/v1/members/{member.MemberId}/history?group=payments");
        var bookings = await manager.GetFromJsonAsync<MemberHistoryResponse>(
            $"/api/v1/members/{member.MemberId}/history?group=bookings");

        Assert.NotNull(all);
        Assert.Equal("all", all.Group);
        Assert.Contains(all.Items, item => item.Type == "Membership");
        Assert.Contains(all.Items, item => item.Type == "Payment");

        Assert.NotNull(memberships);
        Assert.Equal("memberships", memberships.Group);
        Assert.Single(memberships.Items);
        Assert.StartsWith("MBR-", memberships.Items.Single().Title);

        Assert.NotNull(payments);
        Assert.Single(payments.Items);
        Assert.Equal("Payment", payments.Items.Single().Type);
        Assert.True(payments.Items.Single().Amount > 0);

        Assert.NotNull(bookings);
        Assert.Empty(bookings.Items);
    }

    [Fact]
    public async Task MemberReadsOwnHistoryOnly()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var otherUser = await TestApiFactory.CreateUserAsync(factory, OtherMemberEmail, "Member");
        var otherMemberId = await TestApiFactory.CreateMemberAsync(factory, otherUser.Id, "Other Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        var member = await CreateMemberWithMembershipAsync(factory, manager, memberUser.Id, "0907654321");
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var own = await memberClient.GetAsync($"/api/v1/members/{member.MemberId}/history");
        var other = await memberClient.GetAsync($"/api/v1/members/{otherMemberId}/history");
        using var anonymous = factory.CreateClient();
        var anonymousHistory = await anonymous.GetAsync($"/api/v1/members/{member.MemberId}/history");

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousHistory.StatusCode);
    }

    [Fact]
    public async Task HistoryRejectsUnknownMemberAndUnknownGroup()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var unknownMember = await manager.GetAsync($"/api/v1/members/{Guid.NewGuid()}/history");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var member = await CreateMemberWithMembershipAsync(factory, manager, memberUser.Id, "0901234567");
        var invalidGroup = await manager.GetAsync(
            $"/api/v1/members/{member.MemberId}/history?group=everything");

        Assert.Equal(HttpStatusCode.NotFound, unknownMember.StatusCode);
        Assert.Contains(
            MemberErrorCodes.NotFound,
            await unknownMember.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, invalidGroup.StatusCode);
        Assert.Contains(
            MemberErrorCodes.ValidationError,
            await invalidGroup.Content.ReadAsStringAsync(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task SupportRequestAppearsInItsOwnHistoryGroup()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        var member = await CreateMemberWithMembershipAsync(factory, manager, memberUser.Id, "0901234567");
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        Guid paymentId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<
                SportsCenterManagement.Infrastructure.Persistence.SportsCenterDbContext>();
            paymentId = await db.Payments.Where(item => item.MemberId == member.MemberId)
                .Select(item => item.PaymentId).SingleAsync();
        }

        var created = await memberClient.PostAsJsonAsync("/api/v1/support-requests", new
        {
            category = "Payment",
            subject = "Receipt missing",
            description = "I cannot find the receipt for my membership payment.",
            relatedType = "Payment",
            relatedId = paymentId,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var history = await manager.GetFromJsonAsync<MemberHistoryResponse>(
            $"/api/v1/members/{member.MemberId}/history?group=support-requests");

        Assert.NotNull(history);
        Assert.Single(history.Items);
        Assert.Equal("SupportRequest", history.Items.Single().Type);
    }

    private static async Task<MemberResponse> CreateMemberWithMembershipAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        HttpClient manager,
        string userId,
        string phoneNumber)
    {
        var planResponse = await manager.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "History Plan",
            price = 500000,
            durationValue = 1,
            durationUnit = "Month",
            benefits = new[] { new { type = "GroupClass", isUnlimited = true } },
        });
        Assert.Equal(HttpStatusCode.Created, planResponse.StatusCode);
        var plan = await planResponse.Content.ReadFromJsonAsync<PlanResponse>();

        var memberResponse = await manager.PostAsJsonAsync("/api/v1/members", new
        {
            fullName = "History Member",
            phoneNumber,
            userId,
        });
        Assert.Equal(HttpStatusCode.Created, memberResponse.StatusCode);
        var member = await memberResponse.Content.ReadFromJsonAsync<MemberResponse>();
        Assert.NotNull(member);

        using var receiverScope = factory.Services.CreateScope();
        var receiverDb = receiverScope.ServiceProvider.GetRequiredService<SportsCenterManagement.Infrastructure.Persistence.SportsCenterDbContext>();
        var actorId = await receiverDb.Users.Where(user => user.Email == ManagerEmail).Select(user => user.Id).SingleAsync();
        var receiverId = await AddEmployeeAsync(factory, actorId);
        var purchase = await manager.PostCashMembershipAsync(
            $"/api/v1/members/{member.MemberId}/memberships",
            new { planId = plan!.PlanId, receivedAmount = plan!.Price, receivedByEmployeeId = receiverId });
        Assert.Equal(HttpStatusCode.Created, purchase.StatusCode);

        return member;
    }

    private static async Task<Guid> AddEmployeeAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        string userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<
            SportsCenterManagement.Infrastructure.Persistence.SportsCenterDbContext>();
        var employee = new SportsCenterManagement.Domain.Entities.Employee
        {
            EmployeeId = Guid.NewGuid(),
            EmployeeNumber = $"EMP-HIST-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            UserId = userId,
            FullName = "History Cashier",
            PhoneNumber = "0909999999",
            Email = "history-cashier@example.test",
            Position = "Receptionist",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        return employee.EmployeeId;
    }
}
