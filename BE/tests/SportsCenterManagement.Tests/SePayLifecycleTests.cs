using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Payments.SePay;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public partial class SePayCheckoutTests
{
    [Fact]
    public async Task SignedZeroIdProviderProbeIsAcknowledgedWithoutFinancialWrites()
    {
        using var factory = CreateFactory(false);
        using var client = factory.CreateClient();
        const string probe = "{\"id\":0,\"gateway\":\"MBBank\",\"transactionDate\":\"2026-12-07 12:00:00\",\"accountNumber\":\"0000000000\",\"transferType\":\"in\",\"transferAmount\":1000}";
        var response = await SendAsync(client, probe);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("{\"success\":true}", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, probe, false)).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await db.Payments.ToListAsync());
        Assert.Empty(await db.Memberships.ToListAsync());
        Assert.Empty(await db.SePayPaymentEvents.ToListAsync());
    }
    [Fact]
    public async Task ReportsAndReceiptsShowBankTransferWithoutCashier()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, Payload(payment))).StatusCode);
        using var scope = factory.Services.CreateScope();
        var reports = scope.ServiceProvider.GetRequiredService<IReportService>();
        var bank = await reports.GetRevenueAsync(new SportsCenterManagement.Application.Contracts.Reports.RevenueReportQuery { Method = "BankTransfer" });
        var cash = await reports.GetRevenueAsync(new SportsCenterManagement.Application.Contracts.Reports.RevenueReportQuery { Method = "Cash" });
        Assert.True(bank.Succeeded);
        Assert.Equal(payment.Amount, bank.Value!.CollectedAmount);
        Assert.Equal("BankTransfer", Assert.Single(bank.Value.ByMethod).Key);
        Assert.Equal(0, cash.Value!.CollectedAmount);
        var receipt = await scope.ServiceProvider.GetRequiredService<IPaymentService>().GetReceiptAsync(payment.PaymentId, seed.UserId, false);
        Assert.True(receipt.Succeeded);
        Assert.Equal("SePay", receipt.Receipt!.Provider);
        Assert.Equal(1001, receipt.Receipt.ProviderTransactionId);
        Assert.Null(receipt.Receipt.ReceivedByEmployeeId);
        Assert.Null(receipt.Receipt.ReceivedByName);
    }
    [Theory]
    [InlineData("ambiguous", "Unmatched")]
    [InlineData("substring", "Unmatched")]
    [InlineData("overpaid", "AmountMismatch")]
    [InlineData("cancelled", "OrderUnavailable")]
    [InlineData("existing", "FulfillmentConflict")]
    public async Task UnsafeMatchingAndFulfillmentCannotApplyPayment(string scenario, string disposition)
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        if (scenario is "cancelled" or "existing")
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            if (scenario == "cancelled") (await db.Orders.SingleAsync()).Status = "Cancelled";
            else
            {
                var plan = await db.Plans.SingleAsync();
                db.Memberships.Add(new SportsCenterManagement.Domain.Entities.Membership
                {
                    MembershipId = Guid.NewGuid(), MembershipNumber = "EXISTING", MemberId = payment.MemberId,
                    PlanId = plan.PlanId, PaymentId = payment.PaymentId, PlanNameAtPurchase = plan.Name,
                    PriceAtPurchase = payment.Amount, BenefitsAtPurchaseJson = plan.BenefitsJson,
                    StartAt = DateTime.UtcNow.AddDays(-1), EndAt = DateTime.UtcNow.AddDays(5), Status = "Active",
                });
            }
            await db.SaveChangesAsync();
        }
        var content = scenario switch
        {
            "ambiguous" => payment.PaymentInstructions!.TransferContent + " SPORT" + new string('F', 32),
            "substring" => "X" + payment.PaymentInstructions!.TransferContent + "X",
            _ => payment.PaymentInstructions!.TransferContent,
        };
        using var client = factory.CreateClient();
        var response = await SendAsync(client, Payload(payment, amount: scenario == "overpaid" ? payment.Amount + 1 : null, content: content));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var check = factory.Services.CreateScope();
        var actual = check.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal(disposition, (await actual.SePayPaymentEvents.SingleAsync()).Disposition);
        Assert.Equal("Pending", (await actual.Payments.SingleAsync()).Status);
    }

    [Fact]
    public async Task PollingExpiresRequestedPaymentEvenWithMoreThanFiveHundredEarlierPayments()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var row = await db.Payments.SingleAsync();
            row.CreatedAt = DateTime.UtcNow.AddHours(-1);
            row.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            for (var i = 0; i < 501; i++)
                db.Payments.Add(new SportsCenterManagement.Domain.Entities.Payment
                {
                    PaymentId = Guid.NewGuid(), PaymentNumber = "BACKLOG-" + i, OrderId = seed.OrderId, MemberId = row.MemberId,
                    Method = "BankTransfer", Provider = "SePay", Amount = row.Amount,
                    CreatedAt = row.CreatedAt.AddHours(-1), ExpiresAt = row.ExpiresAt.Value.AddHours(-1),
                    BankCode = row.BankCode, BankAccountNumber = row.BankAccountNumber, AccountHolder = row.AccountHolder,
                    FulfillmentSnapshotJson = row.FulfillmentSnapshotJson, TransferReference = "BACKLOG" + i,
                });
            await db.SaveChangesAsync();
        }
        using var operation = factory.Services.CreateScope();
        var result = await operation.ServiceProvider.GetRequiredService<IPaymentService>().GetAsync(payment.PaymentId, seed.UserId, false);
        Assert.Equal("Expired", result.Payment!.Status);
        Assert.Null(result.Payment.PaymentInstructions);
    }
    [Fact]
    public async Task PendingCheckoutReusesReferenceConflictsWithCashAndExpiresWithoutActivation()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var first = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        var repeated = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        Assert.Equal(first.PaymentId, repeated.PaymentId);
        using (var scope = factory.Services.CreateScope())
        {
            var payments = scope.ServiceProvider.GetRequiredService<IPaymentService>();
            var conflict = await payments.CreateAsync(new CreatePaymentRequest { OrderId = seed.OrderId, Method = "Cash" }, seed.UserId, false, null, null);
            Assert.Equal(PaymentErrorCodes.PendingMethodConflict, conflict.ErrorCode);
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var row = await db.Payments.SingleAsync();
            row.CreatedAt = DateTime.UtcNow.AddHours(-1);
            row.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
            var read = await payments.GetAsync(first.PaymentId, seed.UserId, false);
            Assert.Equal("Expired", read.Payment!.Status);
            Assert.Null(read.Payment.PaymentInstructions);
            Assert.Empty(await db.Memberships.ToListAsync());
        }
        var next = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        Assert.NotEqual(first.PaymentId, next.PaymentId);
        Assert.NotEqual(first.PaymentInstructions!.TransferContent, next.PaymentInstructions!.TransferContent);
    }

    [Fact]
    public async Task TimelyBankTransferCanSettleAfterExpiryAndConfigurationChange()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var row = await db.Payments.SingleAsync();
            row.CreatedAt = DateTime.UtcNow.AddHours(-1);
            row.ExpiresAt = DateTime.UtcNow.AddMinutes(-10);
            row.Status = "Expired";
            await db.SaveChangesAsync();
        }
        using var changed = factory.WithWebHostBuilder(builder => builder.UseSetting("SePay:BankAccountNumber", "9999999999").UseSetting("SePay:TransferPrefix", "NEW"));
        using var client = changed.CreateClient();
        var response = await SendAsync(client, Payload(payment, bankUtc: DateTime.UtcNow.AddMinutes(-20)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var verification = factory.Services.CreateScope();
        var actual = verification.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal("Succeeded", (await actual.Payments.SingleAsync()).Status);
        Assert.Single(await actual.Memberships.ToListAsync());
    }

    [Fact]
    public async Task DuplicateIdWithChangedPayloadAndSecondTransferCannotCreditAgain()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, Payload(payment))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, Payload(payment, amount: 1))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, Payload(payment, id: 1002))).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Single(await db.Memberships.ToListAsync());
        Assert.Equal(1, (await db.SePayPaymentEvents.SingleAsync(x => x.ProviderTransactionId == 1001)).PayloadConflictCount);
        Assert.Equal("AlreadySettled", (await db.SePayPaymentEvents.SingleAsync(x => x.ProviderTransactionId == 1002)).Disposition);
        Assert.Equal(1001, (await db.Payments.SingleAsync()).ProviderTransactionId);
    }

    [Fact]
    public async Task CashConfirmationCannotSettleOnlineAndOnlyOwnerOrStaffCanPoll()
    {
        using var factory = CreateFactory();
        var seed = await SeedAsync(factory);
        var payment = await CheckoutAsync(factory, seed.UserId, seed.OrderId);
        var manager = await TestApiFactory.CreateUserAsync(factory, "sepay.manager@example.test", "CenterManager");
        await TestApiFactory.CreateUserAsync(factory, "sepay.other@example.test", "Member");
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IPaymentService>();
        var cash = await service.ConfirmCashAsync(payment.PaymentId, new CashConfirmationRequest(), manager.Id, true, null);
        Assert.Equal(PaymentErrorCodes.PaymentMethodUnsupported, cash.ErrorCode);
        using var other = await TestApiFactory.ClientForAsync(factory, "sepay.other@example.test", TestApiFactory.Password);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/v1/payments/{payment.PaymentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync("/api/v1/payments/sepay-events")).StatusCode);
        using var admin = await TestApiFactory.ClientForAsync(factory, "sepay.manager@example.test", TestApiFactory.Password);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/v1/payments/sepay-events")).StatusCode);
    }

    [Fact]
    public async Task DisabledIntegrationAndUnsupportedProviderCannotCreateBankPayment()
    {
        using var factory = BaseFactory();
        var seed = await SeedAsync(factory);
        using var scope = factory.Services.CreateScope();
        var payments = scope.ServiceProvider.GetRequiredService<IPaymentService>();
        var disabled = await payments.CreateAsync(new CreatePaymentRequest { OrderId = seed.OrderId, Method = "BankTransfer" }, seed.UserId, false, null, null);
        Assert.Equal(PaymentErrorCodes.ProviderUnavailable, disabled.ErrorCode);
        var unsupported = await payments.CreateAsync(new CreatePaymentRequest { OrderId = seed.OrderId, Method = "BankTransfer", Provider = "Unknown" }, seed.UserId, false, null, null);
        Assert.Equal(PaymentErrorCodes.PaymentMethodUnsupported, unsupported.ErrorCode);
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>().Payments.ToListAsync());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("{\"id\":1,\"id\":2}")]
    public async Task SignedMalformedPayloadCannotCreateEvents(string body)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(client, body)).StatusCode);
    }

    [Fact]
    public async Task OversizedWebhookIsRejected()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await SendAsync(client, new string('a', 65537))).StatusCode);
    }
}
