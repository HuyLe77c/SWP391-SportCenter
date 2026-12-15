using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Tests;

public class CashMembershipIntegrityTests
{
    protected virtual WebApplicationFactory<Program> CreateFactory() => TestApiFactory.Create();

    [Theory]
    [InlineData(200000, 200000, 2, true)]
    [InlineData(200000, 100000, 2, false)]
    [InlineData(50000, 50000, 2, true)]
    [InlineData(200000, 200000, 1, false)]
    public async Task UpgradeRequiresConfirmedFullPriceForHigherPlan(int price, int confirmed, int priority, bool allowed)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, "renew", "Receptionist");
        var planId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var current = await db.Memberships.SingleAsync();
            current.Status = "Active";
            current.StartAt = DateTime.UtcNow.AddDays(-1);
            current.EndAt = DateTime.UtcNow.AddDays(20);
            db.Plans.Add(new Plan
            {
                PlanId = planId, Code = "CASH-UP", Priority = priority, Name = "Upgrade plan", Price = price, IsActive = true,
                DurationValue = 1, DurationUnit = "Month", BenefitsJson = current.BenefitsAtPurchaseJson,
            });
            await db.SaveChangesAsync();
        }
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var path = $"/api/v1/memberships/{data.MembershipId}/renew";
        var request = new { planId, receivedAmount = price, upgradePrice = confirmed };
        var response = await client.PostCashMembershipAsync(path, request);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var active = await actual.Memberships.SingleAsync(m => m.Status == "Active");
        if (!allowed)
        {
            Assert.False(response.IsSuccessStatusCode);
            Assert.Equal(data.MembershipId, active.MembershipId);
            Assert.Single(await actual.Payments.ToListAsync());
            return;
        }
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(planId, active.PlanId);
        Assert.Equal(price, active.PriceAtPurchase);
        var previous = await actual.Memberships.SingleAsync(m => m.MembershipId == data.MembershipId);
        Assert.Equal("Cancelled", previous.Status);
        Assert.Equal(previous.CancelledAt, active.StartAt);
        Assert.Equal(active.StartAt.AddMonths(1), active.EndAt);
        Assert.Equal(2, await actual.Payments.CountAsync());
    }

    [Fact]
    public async Task DifferentKeysCannotBuyOverlappingSuccessorTermsForSameMembership()
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, "renew", "Receptionist");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var current = await db.Memberships.SingleAsync();
            current.Status = "Active";
            current.StartAt = DateTime.UtcNow.AddDays(-1);
            current.EndAt = DateTime.UtcNow.AddDays(20);
            await db.SaveChangesAsync();
        }
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(client, data, "renew", "first-term")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await SendAsync(client, data, "renew", "second-term")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(client, data, "renew", "first-term")).StatusCode);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal(2, await actual.Payments.CountAsync());
        Assert.Single(await actual.Memberships.Where(x => x.Status == "Scheduled").ToListAsync());
    }

    [Theory]
    [InlineData("purchase")]
    [InlineData("renew")]
    public async Task EquivalentAmountFormattingReplaysAndChangedPriceRequiresNewConfirmation(string operation)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            (await db.Plans.SingleAsync()).Price = 200000;
            await db.SaveChangesAsync();
        }
        var outdated = await SendAsync(client, data, operation, "changed-price", 100000);
        Assert.Equal(HttpStatusCode.Conflict, outdated.StatusCode);
        var first = await SendAsync(client, data, operation, "changed-price", 200000);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var retry = await SendAsync(client, data, operation, "changed-price", 200000.00m);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await retry.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("purchase")]
    [InlineData("renew")]
    public async Task KeysAreScopedToActorAndEndpoint(string operation)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        using var first = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(first, data, operation, "scoped-key")).StatusCode);
        var memberId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Members.Add(new SportsCenterManagement.Domain.Entities.Member
            {
                MemberId = memberId, MemberNumber = "SCOPE-SECOND", FullName = "Second cash member",
                PhoneNumber = "0907778888", Status = "Active",
            });
            await db.SaveChangesAsync();
        }
        var otherPath = data with { MemberId = memberId };
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(first, otherPath, "purchase", "scoped-key")).StatusCode);
        using var second = await TestApiFactory.ClientForAsync(factory, "other@example.test", TestApiFactory.Password);
        // Same key on a different actor's scope cannot reveal the first actor's cached result.
        var response = await SendAsync(second, data with { OwnId = data.OtherId }, operation, "scoped-key", 99999);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain(MembershipErrorCodes.IdempotencyKeyReused, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var check = factory.Services.CreateScope();
        Assert.Equal(2, await check.ServiceProvider.GetRequiredService<SportsCenterDbContext>().RequestKeys.CountAsync());
    }

    [Theory]
    [InlineData("purchase", "-1", false)]
    [InlineData("renew", "-1", false)]
    [InlineData("purchase", "100000.001", false)]
    [InlineData("renew", "100000.001", false)]
    [InlineData("purchase", "100000.50", true)]
    [InlineData("renew", "100000.50", true)]
    [InlineData("purchase", "0", true)]
    public async Task AmountPrecisionAndBoundsAreEnforced(string operation, string value, bool accepted)
    {
        var amount = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        if (accepted)
        {
            using var setup = factory.Services.CreateScope();
            var db = setup.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            (await db.Plans.SingleAsync()).Price = amount;
            await db.SaveChangesAsync();
        }
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var response = await SendAsync(client, data, operation, "precision", amount);
        Assert.Equal(accepted ? HttpStatusCode.Created : HttpStatusCode.BadRequest, response.StatusCode);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal(accepted ? 1 : 0, await actual.RequestKeys.CountAsync());
        Assert.Equal((operation == "renew" ? 1 : 0) + (accepted ? 1 : 0), await actual.Payments.CountAsync());
    }

    internal static async Task<HttpResponseMessage> SendAsync(HttpClient client, CashReceiverAuthorizationTests.CashData data,
        string operation, string? key, decimal? amount = 100000m)
    {
        var path = operation == "purchase" ? $"/api/v1/members/{data.MemberId}/memberships" : $"/api/v1/memberships/{data.MembershipId}/renew";
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new { planId = data.PlanId, receivedAmount = amount, receivedByEmployeeId = data.OwnId }),
        };
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    [Theory]
    [InlineData("purchase")]
    [InlineData("renew")]
    public async Task RetryReturnsOriginalTransactionEvenAfterPlanChangesAndKeyExpiry(string operation)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var first = await SendAsync(client, data, operation, "retry-original");
        Assert.True(first.StatusCode == HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        var original = (await first.Content.ReadFromJsonAsync<MembershipResponse>())!;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var plan = await db.Plans.SingleAsync();
            plan.Price = 200000;
            plan.IsActive = false;
            var key = await db.RequestKeys.SingleAsync();
            key.CreatedAt = DateTime.UtcNow.AddDays(-2);
            key.ExpiresAt = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        }
        var retry = await SendAsync(client, data, operation, "retry-original");
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        var replay = (await retry.Content.ReadFromJsonAsync<MembershipResponse>())!;
        Assert.Equal(original.MembershipId, replay.MembershipId);
        Assert.Equal(original.PaymentId, replay.PaymentId);
        Assert.Equal(original.PriceAtPurchase, replay.PriceAtPurchase);
        Assert.Equal(original.EndAt, replay.EndAt);
        Assert.Equal(first.Headers.Location, retry.Headers.Location);
        var conflict = await SendAsync(client, data, operation, "retry-original", 200000);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Contains(MembershipErrorCodes.IdempotencyKeyReused, await conflict.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal(operation == "purchase" ? 1 : 2, await actual.Payments.CountAsync());
        Assert.Single(await actual.RequestKeys.ToListAsync());
    }

    [Theory]
    [InlineData("purchase", 99999)]
    [InlineData("purchase", 100001)]
    [InlineData("renew", 99999)]
    [InlineData("renew", 100001)]
    public async Task WrongAmountCreatesNoCashTransactionAndSameKeyCanRetryCorrectInput(string operation, int amount)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var response = await SendAsync(client, data, operation, "correctable", amount);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(MembershipErrorCodes.AmountMismatch, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using (var check = factory.Services.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            Assert.Equal(operation == "purchase" ? 0 : 1, await db.Payments.CountAsync());
            Assert.Empty(await db.RequestKeys.ToListAsync());
            Assert.Empty(await db.ChangeHistory.ToListAsync());
        }
        var corrected = await SendAsync(client, data, operation, "correctable");
        Assert.True(corrected.StatusCode == HttpStatusCode.Created, await corrected.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("purchase", true)]
    [InlineData("purchase", false)]
    [InlineData("renew", true)]
    [InlineData("renew", false)]
    public async Task MissingAmountOrKeyIsRejected(string operation, bool missingKey)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var response = await SendAsync(client, data, operation, missingKey ? null : "missing-amount", missingKey ? 100000 : null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await db.RequestKeys.ToListAsync());
        Assert.Equal(operation == "purchase" ? 0 : 1, await db.Payments.CountAsync());
    }
}
