using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public class CashReceiverAuthorizationTests
{
    protected virtual WebApplicationFactory<Program> CreateFactory() => TestApiFactory.Create();

    [Theory]
    [InlineData("cash", "Receptionist")]
    [InlineData("purchase", "Receptionist")]
    [InlineData("renew", "Receptionist")]
    [InlineData("cash", "CenterManager")]
    [InlineData("purchase", "CenterManager")]
    [InlineData("renew", "CenterManager")]
    public async Task CannotAttributeCashToAnotherEmployee(string operation, string role)
    {
        using var factory = CreateFactory();
        var data = await SeedAsync(factory, operation, role);
        using var actor = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var rejected = await SubmitAsync(actor, data, operation, data.OtherId);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        Assert.Contains("AUTH_FORBIDDEN", await rejected.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await db.ChangeHistory.ToListAsync());
        Assert.Empty(await db.Messages.ToListAsync());
        if (operation == "purchase")
        {
            Assert.Empty(await db.Orders.ToListAsync());
            Assert.Empty(await db.Payments.ToListAsync());
            Assert.Empty(await db.Memberships.ToListAsync());
        }
        else if (operation == "cash")
        {
            var payment = await db.Payments.SingleAsync();
            Assert.Equal("Pending", payment.Status);
            Assert.Null(payment.ReceivedBy);
            Assert.Null(payment.ReceiptCode);
            Assert.Equal("PendingPayment", (await db.Orders.SingleAsync()).Status);
            Assert.Empty(await db.Memberships.ToListAsync());
        }
        else
        {
            Assert.Single(await db.Orders.ToListAsync());
            Assert.Single(await db.Payments.ToListAsync());
            Assert.Equal("Expired", (await db.Memberships.SingleAsync()).Status);
        }
    }

    [Theory]
    [InlineData("cash", false)]
    [InlineData("purchase", false)]
    [InlineData("renew", false)]
    [InlineData("cash", true)]
    [InlineData("purchase", true)]
    [InlineData("renew", true)]
    public async Task OwnEmployeeIsUsedWhenOmittedOrExplicitlySelected(string operation, bool explicitId)
    {
        using var factory = CreateFactory();
        var data = await SeedAsync(factory, operation, "Receptionist");
        using var actor = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var response = await SubmitAsync(actor, data, operation, explicitId ? data.OwnId : null);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var payment = await db.Payments.Where(x => x.ReceivedBy == data.OwnId).SingleAsync();
        Assert.Equal("Succeeded", payment.Status);
        var audit = await db.ChangeHistory.SingleAsync();
        Assert.Equal(data.ActorId, audit.UserId);
        if (operation == "cash")
        {
            var retry = await SubmitAsync(actor, data, operation, data.OtherId);
            Assert.Equal(HttpStatusCode.Forbidden, retry.StatusCode);
            Assert.Equal(data.OwnId, (await db.Payments.AsNoTracking().SingleAsync()).ReceivedBy);
        }
    }

    [Theory]
    [InlineData("cash", false)]
    [InlineData("purchase", false)]
    [InlineData("renew", false)]
    [InlineData("cash", true)]
    [InlineData("purchase", true)]
    [InlineData("renew", true)]
    public async Task NoFallbackWhenOwnEmployeeIsMissingOrInactive(string operation, bool inactive)
    {
        using var factory = CreateFactory();
        var data = await SeedAsync(factory, operation, "CenterManager");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var own = await db.Employees.SingleAsync(x => x.EmployeeId == data.OwnId);
            if (inactive) own.Status = "Inactive";
            else db.Employees.Remove(own);
            await db.SaveChangesAsync();
        }
        using var actor = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var response = await SubmitAsync(actor, data, operation, null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("PAYMENT_RECEIVER_REQUIRED", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await actual.ChangeHistory.ToListAsync());
        Assert.False(await actual.Payments.AnyAsync(x => x.ReceivedBy == data.OwnId));
        Assert.Equal(operation == "renew" ? 1 : 0, await actual.Memberships.CountAsync());
    }

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, CashData data, string operation, Guid? receiver)
        => operation switch
        {
            "cash" => client.PostAsJsonAsync($"/api/v1/payments/{data.PaymentId}/cash-confirmation", new { receivedByEmployeeId = receiver }),
            "purchase" => client.PostCashMembershipAsync($"/api/v1/members/{data.MemberId}/memberships", new { planId = data.PlanId, receivedAmount = 100000m, receivedByEmployeeId = receiver }),
            _ => client.PostCashMembershipAsync($"/api/v1/memberships/{data.MembershipId}/renew", new { planId = data.PlanId, receivedAmount = 100000m, receivedByEmployeeId = receiver }),
        };

    internal static async Task<CashData> SeedAsync(WebApplicationFactory<Program> factory, string operation, string role)
    {
        var actor = await TestApiFactory.CreateUserAsync(factory, "actor@example.test", role);
        var other = await TestApiFactory.CreateUserAsync(factory, "other@example.test", "Receptionist");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var own = new Employee { EmployeeId = Guid.NewGuid(), EmployeeNumber = "EMP-A", UserId = actor.Id, FullName = "Cashier A", PhoneNumber = "0901111111", Email = actor.Email!, Position = "Receptionist", Status = "Active" };
        var target = new Employee { EmployeeId = Guid.NewGuid(), EmployeeNumber = "EMP-B", UserId = other.Id, FullName = "Cashier B", PhoneNumber = "0902222222", Email = other.Email!, Position = "Receptionist", Status = "Active" };
        var member = new Member { MemberId = Guid.NewGuid(), MemberNumber = "MEM-CASH", FullName = "Cash member", PhoneNumber = "0903333333", Status = "Active" };
        var plan = new Plan { PlanId = Guid.NewGuid(), Code = "PLAN-CASH", Name = "Cash plan", DurationValue = 1, DurationUnit = "Month", Price = 100000, BenefitsJson = "[{\"type\":\"GroupClass\",\"isUnlimited\":true}]" };
        db.AddRange(own, target, member, plan);
        var paymentId = Guid.NewGuid();
        var membershipId = Guid.NewGuid();
        if (operation != "purchase")
        {
            var order = new Order { OrderId = Guid.NewGuid(), OrderNumber = "ORD-CASH", MemberId = member.MemberId, PlanId = plan.PlanId, OrderType = "Membership", Subtotal = plan.Price, Status = operation == "renew" ? "Paid" : "PendingPayment" };
            var payment = new Payment { PaymentId = paymentId, PaymentNumber = "PAY-CASH", OrderId = order.OrderId, MemberId = member.MemberId, Amount = plan.Price, Status = operation == "renew" ? "Succeeded" : "Pending", PaidAt = operation == "renew" ? DateTime.UtcNow.AddDays(-60) : null, ReceivedBy = operation == "renew" ? target.EmployeeId : null };
            db.AddRange(order, payment);
            if (operation == "renew")
                db.Memberships.Add(new Membership { MembershipId = membershipId, MembershipNumber = "MS-CASH", MemberId = member.MemberId, PlanId = plan.PlanId, PaymentId = payment.PaymentId, PlanNameAtPurchase = plan.Name, BenefitsAtPurchaseJson = plan.BenefitsJson, PriceAtPurchase = plan.Price, StartAt = DateTime.UtcNow.AddDays(-60), EndAt = DateTime.UtcNow.AddDays(-30), Status = "Expired" });
        }
        await db.SaveChangesAsync();
        return new CashData(actor.Id, own.EmployeeId, target.EmployeeId, member.MemberId, plan.PlanId, paymentId, membershipId);
    }

    internal sealed record CashData(string ActorId, Guid OwnId, Guid OtherId, Guid MemberId, Guid PlanId, Guid PaymentId, Guid MembershipId);
}
