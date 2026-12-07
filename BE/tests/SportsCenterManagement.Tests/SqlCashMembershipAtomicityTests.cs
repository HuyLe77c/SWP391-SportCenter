using System.Net;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Memberships;
using SportsCenterManagement.Infrastructure.Notifications;
using Microsoft.Extensions.Logging.Abstractions;

namespace SportsCenterManagement.Tests;

public sealed partial class SqlCashMembershipIntegrityTests
{
    [Fact]
    public async Task ConcurrentPlanPriceUpdateCannotChangeValidatedPriceBeforeCashCommit()
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, "purchase", "Receptionist");
        var probe = new PlanPriceUpdateProbe(connectionString, data.PlanId);
        await using var db = new SportsCenterDbContext(new DbContextOptionsBuilder<SportsCenterDbContext>()
            .UseSqlServer(connectionString).AddInterceptors(probe).Options);
        var service = new MembershipService(db, new AuditWriter(db, NullLogger<AuditWriter>.Instance),
            new NotificationPublisher(db, NullLogger<NotificationPublisher>.Instance));
        var result = await new CashMembershipOperations(db, service).PurchaseAsync(data.MemberId,
            new PurchaseMembershipRequest { PlanId = data.PlanId, ReceivedAmount = 100000 },
            data.ActorId, null, "stable-price");
        Assert.True(result.Succeeded, result.Detail);
        Assert.True(probe.UpdateWasBlocked);
        Assert.Equal(100000, (await db.Payments.AsNoTracking().SingleAsync()).Amount);
        Assert.Equal(100000, (await db.Plans.AsNoTracking().SingleAsync()).Price);
    }

    private sealed class PlanPriceUpdateProbe(string sqlConnection, Guid planId) : SaveChangesInterceptor
    {
        public bool UpdateWasBlocked { get; private set; }
        private bool attempted;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (attempted || !eventData.Context!.ChangeTracker.Entries<SportsCenterManagement.Domain.Entities.Order>()
                .Any(entry => entry.State == EntityState.Added)) return result;
            attempted = true;
            await using var sql = new SqlConnection(sqlConnection);
            await sql.OpenAsync(cancellationToken);
            await using var command = new SqlCommand("SET LOCK_TIMEOUT 1000; UPDATE dbo.Plans SET Price = 200000 WHERE PlanId = @plan", sql);
            command.Parameters.AddWithValue("@plan", planId);
            try { await command.ExecuteNonQueryAsync(cancellationToken); }
            catch (SqlException exception) when (exception.Number == 1222) { UpdateWasBlocked = true; }
            return result;
        }
    }
    [Theory]
    [InlineData("purchase")]
    [InlineData("renew")]
    public async Task ConcurrentSameKeyWithDifferentValidPlansCannotCreateTwoTransactions(string operation)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        var otherPlanId = Guid.NewGuid();
        using (var setup = factory.Services.CreateScope())
        {
            var db = setup.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Plans.Add(new SportsCenterManagement.Domain.Entities.Plan
            {
                PlanId = otherPlanId, Code = "OTHER-VALID", Name = "Other valid plan", Price = 100000,
                DurationValue = 1, DurationUnit = "Month", BenefitsJson = "[]",
            });
            await db.SaveChangesAsync();
        }
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var results = await Task.WhenAll(SendAsync(client, data, operation, "competing-payloads"),
            SendAsync(client, data with { PlanId = otherPlanId }, operation, "competing-payloads"));
        Assert.Single(results, x => x.StatusCode == HttpStatusCode.Created);
        var rejected = Assert.Single(results, x => x.StatusCode == HttpStatusCode.Conflict);
        Assert.Contains(MembershipErrorCodes.IdempotencyKeyReused, await rejected.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal(operation == "renew" ? 2 : 1, await actual.Payments.CountAsync());
        Assert.Single(await actual.RequestKeys.ToListAsync());
    }
    [Fact]
    public async Task CashOrchestratorAndInnerMembershipServiceShareOneSqlTransaction()
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, "purchase", "Receptionist");
        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ICashMembershipOperations>().PurchaseAsync(data.MemberId,
            new PurchaseMembershipRequest { PlanId = data.PlanId, ReceivedAmount = 100000, ReceivedByEmployeeId = data.OwnId },
            data.ActorId, null, "direct-transaction-test");
        Assert.True(result.Succeeded, result.Detail);
    }
    [Theory]
    [InlineData("purchase")]
    [InlineData("renew")]
    public async Task ConcurrentRequestsWithSameKeyReturnOneFinancialOperation(string operation)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        using var first = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        using var second = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var responses = await Task.WhenAll(SendAsync(first, data, operation, "concurrent-key"), SendAsync(second, data, operation, "concurrent-key"));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(await responses[0].Content.ReadAsStringAsync(), await responses[1].Content.ReadAsStringAsync());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal(operation == "purchase" ? 1 : 2, await db.Payments.CountAsync());
        Assert.Single(await db.RequestKeys.ToListAsync());
        Assert.Equal(201, (await db.RequestKeys.SingleAsync()).ResultCode);
    }

    [Theory]
    [InlineData("purchase")]
    [InlineData("renew")]
    public async Task FailureSavingIdempotencyResultRollsBackMoneyAndAllowsSameKeyRetry(string operation)
    {
        using var factory = CreateFactory();
        var data = await CashReceiverAuthorizationTests.SeedAsync(factory, operation, "Receptionist");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER dbo.FailCashResult ON dbo.RequestKeys AFTER INSERT AS BEGIN THROW 51000, 'Synthetic cash result persistence failure', 1; END");
        }
        using var client = await TestApiFactory.ClientForAsync(factory, "actor@example.test", TestApiFactory.Password);
        var failed = await SendAsync(client, data, operation, "retry-after-rollback");
        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        Assert.Contains(MembershipErrorCodes.ConcurrencyConflict, await failed.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using (var check = factory.Services.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            Assert.Equal(operation == "purchase" ? 0 : 1, await db.Payments.CountAsync());
            Assert.Equal(operation == "purchase" ? 0 : 1, await db.Orders.CountAsync());
            Assert.Equal(operation == "purchase" ? 0 : 1, await db.Memberships.CountAsync());
            Assert.Empty(await db.RequestKeys.ToListAsync());
            Assert.Empty(await db.ChangeHistory.ToListAsync());
            Assert.Empty(await db.Messages.ToListAsync());
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER dbo.FailCashResult");
        }
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(client, data, operation, "retry-after-rollback")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await SendAsync(client, data, operation, "retry-after-rollback")).StatusCode);
        using var verify = factory.Services.CreateScope();
        var actual = verify.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal(operation == "purchase" ? 1 : 2, await actual.Payments.CountAsync());
        Assert.Single(await actual.RequestKeys.ToListAsync());
    }
}
