using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed partial class SqlSePayCheckoutTests
{
    private static string BeforeSePay(SportsCenterDbContext db)
    {
        var migrations = db.Database.GetMigrations().ToList();
        var index = migrations.FindIndex(id => id.EndsWith("_AddSePayPayments", StringComparison.Ordinal));
        Assert.True(index > 0, "AddSePayPayments and its predecessor must exist.");
        return migrations[index - 1];
    }

    [Fact]
    public async Task SqlConstraintsRejectFakeOnlineReceiverAndPolicyRestoresOnEmptyRollback()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlRawAsync("UPDATE dbo.Payments SET Provider = NULL WHERE Method = 'BankTransfer'"));
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlRawAsync("UPDATE dbo.Payments SET Status = 'Succeeded', PaidAt = SYSUTCDATETIME() WHERE Method = 'BankTransfer'"));
        await db.Database.ExecuteSqlRawAsync("DELETE dbo.ChangeHistory WHERE RecordType = 'Payment'; DELETE dbo.Payments WHERE Method = 'BankTransfer'; INSERT dbo.Settings(Name,ValueJson) VALUES(N'paymentPolicy', {0})", "{\"methods\":[\"Cash\",\"BankTransfer\"],\"currency\":\"VND\"}");
        var previous = BeforeSePay(db);
        await db.GetService<IMigrator>().MigrateAsync(previous);
        var policy = await db.Settings.AsNoTracking().SingleAsync(x => x.Name == "paymentPolicy");
        Assert.DoesNotContain("BankTransfer", policy.ValueJson, StringComparison.Ordinal);
        Assert.Contains("VND", policy.ValueJson, StringComparison.Ordinal);
        await db.Database.MigrateAsync();
        Assert.Contains("BankTransfer", (await db.Settings.AsNoTracking().SingleAsync(x => x.Name == "paymentPolicy")).ValueJson, StringComparison.Ordinal);
        Assert.False(db.Database.HasPendingModelChanges());
    }
    [Fact]
    public async Task ConcurrentWebhookSettlesExactlyOnce()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using var client = factory.CreateClient();
        var body = Payload(payment);
        var responses = await Task.WhenAll(SendAsync(client, body), SendAsync(client, body));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        using var check = factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Single(await db.Memberships.ToListAsync());
        Assert.Single(await db.SePayPaymentEvents.ToListAsync());
        Assert.Equal("Succeeded", (await db.Payments.SingleAsync()).Status);
    }

    [Fact]
    public async Task MemberInsertFailureRollsBackSettlementAndWebhookRetryAppliesOnce()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER dbo.FailSePayMemberInsert ON dbo.Memberships AFTER INSERT AS BEGIN THROW 51000, 'Synthetic membership insert failure', 1; END");
        }
        using var client = factory.CreateClient();
        var body = Payload(payment);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SendAsync(client, body)).StatusCode);
        using (var check = factory.Services.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            Assert.Equal("Pending", (await db.Payments.SingleAsync()).Status);
            Assert.Equal("PendingPayment", (await db.Orders.SingleAsync()).Status);
            Assert.Empty(await db.Memberships.ToListAsync());
            Assert.Empty(await db.SePayPaymentEvents.ToListAsync());
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER dbo.FailSePayMemberInsert");
        }
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, body)).StatusCode);
        using var final = factory.Services.CreateScope();
        Assert.Single(await final.ServiceProvider.GetRequiredService<SportsCenterDbContext>().Memberships.ToListAsync());
    }

    [Fact]
    public async Task MigrationDownCannotDiscardOnlineFinancialRecords()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var previous = BeforeSePay(db);
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.GetService<IMigrator>().MigrateAsync(previous));
        Assert.Equal("BankTransfer", (await db.Payments.SingleAsync()).Method);
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
