using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public partial class SePayCheckoutTests
{
    protected static readonly string Secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    protected virtual WebApplicationFactory<Program> BaseFactory() => TestApiFactory.Create();
    protected WebApplicationFactory<Program> CreateFactory(bool legacy = true) => BaseFactory().WithWebHostBuilder(builder => builder
        .UseSetting("SePay:Enabled", "true").UseSetting("SePay:BankCode", "VCB")
        .UseSetting("SePay:BankAccountNumber", "0000000000").UseSetting("SePay:AccountHolder", "SYNTHETIC CENTRE")
        .UseSetting("SePay:WebhookSecret", Secret).UseSetting("Api:LegacyResponses", legacy ? "true" : "false"));

    protected static async Task<(string UserId, Guid OrderId)> SeedAsync(WebApplicationFactory<Program> factory)
    {
        var user = await TestApiFactory.CreateUserAsync(factory, "sepay.member@example.test", "Member");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var member = new Member { MemberId = Guid.NewGuid(), MemberNumber = "SEP-MEMBER", UserId = user.Id, FullName = "Synthetic online member", PhoneNumber = "0904445555", Status = "Active" };
        var plan = new Plan { PlanId = Guid.NewGuid(), Code = "SEP-PLAN", Name = "Online snapshot plan", Price = 100000, DurationValue = 1, DurationUnit = "Month", BenefitsJson = "[{\"type\":\"GroupClass\",\"isUnlimited\":true}]" };
        var order = new Order { OrderId = Guid.NewGuid(), OrderNumber = "SEP-ORDER", MemberId = member.MemberId, PlanId = plan.PlanId, OrderType = "Membership", Subtotal = plan.Price, Status = "PendingPayment" };
        db.AddRange(member, plan, order);
        await db.SaveChangesAsync();
        return (user.Id, order.OrderId);
    }

    protected static async Task<PaymentResponse> CheckoutAsync(WebApplicationFactory<Program> factory, string userId, Guid orderId)
    {
        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<IPaymentService>().CreateAsync(new CreatePaymentRequest { OrderId = orderId, Method = "BankTransfer", Provider = "SePay" }, userId, false, null, null);
        Assert.True(result.Succeeded, result.Detail);
        return result.Payment!;
    }

    protected static string Payload(PaymentResponse payment, long id = 1001, decimal? amount = null, string account = "0000000000", string direction = "in", string? content = null, DateTime? bankUtc = null)
    {
        var bankTime = TimeZoneInfo.ConvertTimeFromUtc(bankUtc ?? DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"));
        return JsonSerializer.Serialize(new { id, gateway = "Vietcombank", transactionDate = bankTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), accountNumber = account, transferType = direction, transferAmount = amount ?? payment.Amount, content = content ?? payment.PaymentInstructions!.TransferContent, referenceCode = "SYNTHETIC-REF" });
    }

    protected static async Task<HttpResponseMessage> SendAsync(HttpClient client, string body, bool valid = true, long? at = null)
    {
        var timestamp = (at ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds()).ToString(CultureInfo.InvariantCulture);
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secret), Encoding.UTF8.GetBytes(timestamp + "." + body))).ToLowerInvariant();
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sepay") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        message.Headers.Add("X-SePay-Timestamp", timestamp);
        message.Headers.Add("X-SePay-Signature", "sha256=" + (valid ? signature : new string('0', 64)));
        return await client.SendAsync(message);
    }

    [Fact]
    public async Task ValidWebhookSettlesOnceUsingCheckoutSnapshotAndReturnsExactProviderJson()
    {
        using var factory = CreateFactory(false);
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var plan = await db.Plans.SingleAsync();
            plan.Name = "Changed catalog";
            plan.DurationValue = 8;
            plan.BenefitsJson = "[]";
            await db.SaveChangesAsync();
        }
        using var client = factory.CreateClient();
        var payload = Payload(payment);
        var response = await SendAsync(client, payload);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"success\":true}", await response.Content.ReadAsStringAsync());
        var retry = await SendAsync(client, payload);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        using var verification = factory.Services.CreateScope();
        var actual = verification.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var stored = await actual.Payments.SingleAsync();
        Assert.Equal("Succeeded", stored.Status);
        Assert.Null(stored.ReceivedBy);
        Assert.Equal(1001, stored.ProviderTransactionId);
        Assert.Equal("Paid", (await actual.Orders.SingleAsync()).Status);
        var membership = await actual.Memberships.SingleAsync();
        Assert.Equal("Online snapshot plan", membership.PlanNameAtPurchase);
        Assert.NotEqual("[]", membership.BenefitsAtPurchaseJson);
        Assert.Equal("Applied", (await actual.SePayPaymentEvents.SingleAsync()).Disposition);
        Assert.Single(await actual.ChangeHistory.Where(x => x.Action == "SettleSePayPayment").ToListAsync());
        Assert.Equal(2, await actual.Messages.CountAsync());
    }

    [Theory]
    [InlineData("amount", "AmountMismatch")]
    [InlineData("account", "WrongAccount")]
    [InlineData("out", "IgnoredOutgoing")]
    [InlineData("unknown", "Unmatched")]
    [InlineData("late", "LatePayment")]
    [InlineData("blocked", "OrderUnavailable")]
    public async Task MismatchesAreJournaledWithoutActivatingMembership(string scenario, string disposition)
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        if (scenario == "blocked")
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            (await db.Members.SingleAsync()).Status = "Blocked";
            await db.SaveChangesAsync();
        }
        using var client = factory.CreateClient();
        var body = Payload(payment, amount: scenario == "amount" ? payment.Amount - 1 : null,
            account: scenario == "account" ? "9999999999" : "0000000000", direction: scenario == "out" ? "out" : "in",
            content: scenario == "unknown" ? "UNKNOWN" : null, bankUtc: scenario == "late" ? DateTime.UtcNow.AddHours(1) : null);
        var response = await SendAsync(client, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal(disposition, (await actual.SePayPaymentEvents.SingleAsync()).Disposition);
        Assert.Equal("Pending", (await actual.Payments.SingleAsync()).Status);
        Assert.Empty(await actual.Memberships.ToListAsync());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, -301)]
    [InlineData(true, 301)]
    public async Task InvalidSignatureOrTimestampCannotWriteFinancialData(bool valid, int seconds)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var response = await SendAsync(client, "{}", valid, DateTimeOffset.UtcNow.ToUnixTimeSeconds() + seconds);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>().SePayPaymentEvents.ToListAsync());
    }
}
