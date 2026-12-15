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
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class OnlineMembershipRenewalTests
{
    private static readonly string WebhookSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private static WebApplicationFactory<Program> CreateFactory(bool sepayEnabled = true)
        => TestApiFactory.Create().WithWebHostBuilder(builder => builder
            .UseSetting("SePay:Enabled", sepayEnabled ? "true" : "false")
            .UseSetting("SePay:BankCode", "VCB")
            .UseSetting("SePay:BankAccountNumber", "0000000000")
            .UseSetting("SePay:AccountHolder", "SYNTHETIC CENTRE")
            .UseSetting("SePay:WebhookSecret", WebhookSecret));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MemberCanRenewActiveMembershipOnlineAndSettleViaSePayWebhook(bool upgrade)
    {
        using var factory = CreateFactory();
        var memberEmail = "renew-active@example.test";
        var user = await TestApiFactory.CreateUserAsync(factory, memberEmail, "Member");

        Guid currentMembershipId;
        DateTime currentEndAt;
        Guid renewPlanId;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var now = DateTime.UtcNow;
            var member = new Member
            {
                MemberId = Guid.NewGuid(),
                MemberNumber = "MEM-RENEW-1",
                UserId = user.Id,
                FullName = "Synthetic Renew Member",
                PhoneNumber = "0908111222",
                Status = "Active",
            };
            var plan = new Plan
            {
                PlanId = Guid.NewGuid(),
                Code = "RENEW-M1",
                Name = "Monthly Standard",
                Price = 250000m,
                DurationValue = 1,
                DurationUnit = "Month",
                BenefitsJson = "[{\"type\":\"GroupClass\",\"isUnlimited\":true}]",
                IsActive = true,
            };
            var existingOrder = new Order
            {
                OrderId = Guid.NewGuid(),
                OrderNumber = "ORD-RENEW-INIT-1",
                MemberId = member.MemberId,
                PlanId = plan.PlanId,
                OrderType = "Membership",
                Subtotal = plan.Price,
                Status = "Paid",
            };
            var existingPayment = new Payment
            {
                PaymentId = Guid.NewGuid(),
                OrderId = existingOrder.OrderId,
                PaymentNumber = "PAY-RENEW-INIT-1",
                MemberId = member.MemberId,
                Amount = plan.Price,
                Method = "Cash",
                Status = "Succeeded",
                PaidAt = now.AddDays(-15),
            };
            currentEndAt = now.AddDays(15);
            var currentMembership = new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-RENEW-INIT-1",
                MemberId = member.MemberId,
                PlanId = plan.PlanId,
                PaymentId = existingPayment.PaymentId,
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = now.AddDays(-15),
                EndAt = currentEndAt,
                Status = "Active",
            };

            db.AddRange(member, plan, existingOrder, existingPayment, currentMembership);
            await db.SaveChangesAsync();

            currentMembershipId = currentMembership.MembershipId;
            renewPlanId = plan.PlanId;
            if (upgrade)
            {
                renewPlanId = Guid.NewGuid();
                db.Plans.Add(new Plan
                {
                    PlanId = renewPlanId, Code = "VIP", Name = "VIP", Priority = 2, Price = 150000m,
                    DurationValue = 1, DurationUnit = "Year", BenefitsJson = plan.BenefitsJson, IsActive = true,
                });
                await db.SaveChangesAsync();
            }
        }

        decimal? upgradePrice = upgrade ? 150000m : null;
        using var memberClient = await TestApiFactory.ClientForAsync(factory, memberEmail, TestApiFactory.Password);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/memberships/{currentMembershipId}/renew-online")
        {
            Content = JsonContent.Create(new { planId = renewPlanId, paymentMethod = "BankTransfer", upgradePrice }),
        };
        request.Headers.Add("Idempotency-Key", "renew-online-key-1");

        var startResponse = await memberClient.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, startResponse.StatusCode);

        var payment = await startResponse.Content.ReadFromJsonAsync<PaymentResponse>();
        Assert.NotNull(payment);
        Assert.Equal("BankTransfer", payment.Method);
        Assert.Equal("SePay", payment.Provider);
        Assert.Equal(upgradePrice ?? 250000m, payment.Amount);
        using (var pendingScope = factory.Services.CreateScope())
        {
            var pending = pendingScope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            Assert.Equal("Active", (await pending.Memberships.SingleAsync()).Status);
        }
        Assert.NotNull(payment.PaymentInstructions);

        // Idempotent replay with same key returns the same checkout payment
        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/memberships/{currentMembershipId}/renew-online")
        {
            Content = JsonContent.Create(new { planId = renewPlanId, paymentMethod = "BankTransfer", upgradePrice }),
        };
        replayRequest.Headers.Add("Idempotency-Key", "renew-online-key-1");
        var replayResponse = await memberClient.SendAsync(replayRequest);
        Assert.True(replayResponse.IsSuccessStatusCode);
        var replayedPayment = await replayResponse.Content.ReadFromJsonAsync<PaymentResponse>();
        Assert.NotNull(replayedPayment);
        Assert.Equal(payment.PaymentId, replayedPayment.PaymentId);

        using var webhookClient = factory.CreateClient();
        var webhookPayload = BuildWebhookPayload(payment, transactionId: 9001);
        var webhookResponse = await SendWebhookAsync(webhookClient, webhookPayload);
        Assert.Equal(HttpStatusCode.OK, webhookResponse.StatusCode);

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var memberships = await verifyDb.Memberships
            .OrderBy(x => x.StartAt)
            .ToListAsync();

        Assert.Equal(2, memberships.Count);
        var renewed = memberships[1];
        Assert.Equal(currentMembershipId, renewed.RenewedFromId);
        if (upgrade)
        {
            Assert.Equal("Cancelled", memberships[0].Status);
            Assert.Equal(memberships[0].CancelledAt, renewed.StartAt);
            Assert.Equal("Active", renewed.Status);
            Assert.Equal(renewPlanId, renewed.PlanId);
            Assert.True(renewed.StartAt < currentEndAt);
            Assert.Equal(renewed.StartAt.AddYears(1), renewed.EndAt);
        }
        else
        {
            Assert.Equal("Scheduled", renewed.Status);
            Assert.Equal(currentEndAt, renewed.StartAt);
            Assert.Equal(currentEndAt.AddMonths(1), renewed.EndAt);
        }
        Assert.Equal(payment.PaymentId, renewed.PaymentId);
    }

    [Fact]
    public async Task MemberCanRenewExpiredMembershipOnlineAndActivateImmediately()
    {
        using var factory = CreateFactory();
        var memberEmail = "renew-expired@example.test";
        var user = await TestApiFactory.CreateUserAsync(factory, memberEmail, "Member");

        Guid expiredMembershipId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var now = DateTime.UtcNow;
            var member = new Member
            {
                MemberId = Guid.NewGuid(),
                MemberNumber = "MEM-RENEW-2",
                UserId = user.Id,
                FullName = "Expired Member",
                PhoneNumber = "0908333444",
                Status = "Active",
            };
            var plan = new Plan
            {
                PlanId = Guid.NewGuid(),
                Code = "RENEW-D10",
                Name = "10-Day Pass",
                Price = 150000m,
                DurationValue = 10,
                DurationUnit = "Day",
                BenefitsJson = "[{\"type\":\"Gym\",\"isUnlimited\":true}]",
                IsActive = true,
            };
            var oldOrder = new Order
            {
                OrderId = Guid.NewGuid(),
                OrderNumber = "ORD-RENEW-INIT-2",
                MemberId = member.MemberId,
                PlanId = plan.PlanId,
                OrderType = "Membership",
                Subtotal = plan.Price,
                Status = "Paid",
            };
            var oldPayment = new Payment
            {
                PaymentId = Guid.NewGuid(),
                OrderId = oldOrder.OrderId,
                PaymentNumber = "PAY-RENEW-INIT-2",
                MemberId = member.MemberId,
                Amount = plan.Price,
                Method = "Cash",
                Status = "Succeeded",
                PaidAt = now.AddDays(-20),
            };
            var expiredMembership = new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-RENEW-INIT-2",
                MemberId = member.MemberId,
                PlanId = plan.PlanId,
                PaymentId = oldPayment.PaymentId,
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = now.AddDays(-20),
                EndAt = now.AddDays(-10),
                Status = "Expired",
            };

            db.AddRange(member, plan, oldOrder, oldPayment, expiredMembership);
            await db.SaveChangesAsync();
            expiredMembershipId = expiredMembership.MembershipId;
        }

        using var memberClient = await TestApiFactory.ClientForAsync(factory, memberEmail, TestApiFactory.Password);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/memberships/{expiredMembershipId}/renew-online")
        {
            // Omit planId to renew the existing plan
            Content = JsonContent.Create(new { paymentMethod = "BankTransfer" }),
        };
        request.Headers.Add("Idempotency-Key", "renew-expired-key-1");

        var startResponse = await memberClient.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, startResponse.StatusCode);
        var payment = await startResponse.Content.ReadFromJsonAsync<PaymentResponse>();
        Assert.NotNull(payment);

        using var webhookClient = factory.CreateClient();
        var webhookResponse = await SendWebhookAsync(webhookClient, BuildWebhookPayload(payment, transactionId: 9002));
        Assert.Equal(HttpStatusCode.OK, webhookResponse.StatusCode);

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var renewed = await verifyDb.Memberships.SingleAsync(x => x.RenewedFromId == expiredMembershipId);
        Assert.Equal("Active", renewed.Status);
        Assert.Equal(150000m, renewed.PriceAtPurchase);
    }

    [Fact]
    public async Task OtherMemberCannotRenewAndUnavailableOrDuplicateReturnsExpectedStatus()
    {
        using var factory = CreateFactory();
        var ownerEmail = "renew-owner@example.test";
        var otherEmail = "renew-other@example.test";
        var ownerUser = await TestApiFactory.CreateUserAsync(factory, ownerEmail, "Member");
        await TestApiFactory.CreateUserAsync(factory, otherEmail, "Member");

        Guid membershipId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var now = DateTime.UtcNow;
            var owner = new Member
            {
                MemberId = Guid.NewGuid(),
                MemberNumber = "MEM-RENEW-3",
                UserId = ownerUser.Id,
                FullName = "Owner Member",
                PhoneNumber = "0908555666",
                Status = "Active",
            };
            var plan = new Plan
            {
                PlanId = Guid.NewGuid(),
                Code = "RENEW-M3",
                Name = "Quarter Plan",
                Price = 600000m,
                DurationValue = 3,
                DurationUnit = "Month",
                BenefitsJson = "[{\"type\":\"Gym\",\"isUnlimited\":true}]",
                IsActive = true,
            };
            var order = new Order
            {
                OrderId = Guid.NewGuid(),
                OrderNumber = "ORD-RENEW-INIT-3",
                MemberId = owner.MemberId,
                PlanId = plan.PlanId,
                OrderType = "Membership",
                Subtotal = plan.Price,
                Status = "Paid",
            };
            var payment = new Payment
            {
                PaymentId = Guid.NewGuid(),
                OrderId = order.OrderId,
                PaymentNumber = "PAY-RENEW-INIT-3",
                MemberId = owner.MemberId,
                Amount = plan.Price,
                Method = "Cash",
                Status = "Succeeded",
                PaidAt = now.AddDays(-5),
            };
            var current = new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-RENEW-INIT-3",
                MemberId = owner.MemberId,
                PlanId = plan.PlanId,
                PaymentId = payment.PaymentId,
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = now.AddDays(-5),
                EndAt = now.AddDays(85),
                Status = "Active",
            };
            var alreadyScheduled = new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-RENEW-SCH-3",
                MemberId = owner.MemberId,
                PlanId = plan.PlanId,
                PaymentId = payment.PaymentId,
                RenewedFromId = current.MembershipId,
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = now.AddDays(85),
                EndAt = now.AddDays(175),
                Status = "Scheduled",
            };

            db.AddRange(owner, plan, order, payment, current, alreadyScheduled);
            await db.SaveChangesAsync();
            membershipId = current.MembershipId;
        }

        using var ownerClient = await TestApiFactory.ClientForAsync(factory, ownerEmail, TestApiFactory.Password);
        using var otherClient = await TestApiFactory.ClientForAsync(factory, otherEmail, TestApiFactory.Password);

        using var otherReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/memberships/{membershipId}/renew-online")
        {
            Content = JsonContent.Create(new { paymentMethod = "BankTransfer" }),
        };
        otherReq.Headers.Add("Idempotency-Key", "other-renew-key");
        var otherRes = await otherClient.SendAsync(otherReq);
        Assert.Equal(HttpStatusCode.Forbidden, otherRes.StatusCode);

        using var dupReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/memberships/{membershipId}/renew-online")
        {
            Content = JsonContent.Create(new { paymentMethod = "BankTransfer" }),
        };
        dupReq.Headers.Add("Idempotency-Key", "dup-renew-key");
        var dupRes = await ownerClient.SendAsync(dupReq);
        Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);

        using var notFoundReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/memberships/{Guid.NewGuid()}/renew-online")
        {
            Content = JsonContent.Create(new { paymentMethod = "BankTransfer" }),
        };
        notFoundReq.Headers.Add("Idempotency-Key", "missing-renew-key");
        var notFoundRes = await ownerClient.SendAsync(notFoundReq);
        Assert.Equal(HttpStatusCode.NotFound, notFoundRes.StatusCode);

        using var disabledFactory = CreateFactory(sepayEnabled: false);
        await TestApiFactory.CreateUserAsync(disabledFactory, ownerEmail, "Member");
        using var disabledClient = await TestApiFactory.ClientForAsync(disabledFactory, ownerEmail, TestApiFactory.Password);
        using var disabledReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/memberships/{Guid.NewGuid()}/renew-online")
        {
            Content = JsonContent.Create(new { paymentMethod = "BankTransfer" }),
        };
        disabledReq.Headers.Add("Idempotency-Key", "disabled-renew-key");
        var disabledRes = await disabledClient.SendAsync(disabledReq);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, disabledRes.StatusCode);
    }

    private static string BuildWebhookPayload(PaymentResponse payment, long transactionId)
    {
        var bankTime = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh"));

        return JsonSerializer.Serialize(new
        {
            id = transactionId,
            gateway = "Vietcombank",
            transactionDate = bankTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            accountNumber = "0000000000",
            transferType = "in",
            transferAmount = payment.Amount,
            content = payment.PaymentInstructions!.TransferContent,
            referenceCode = $"REF-{transactionId}",
        });
    }

    private static async Task<HttpResponseMessage> SendWebhookAsync(HttpClient client, string body)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var signature = Convert.ToHexString(
            HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(WebhookSecret),
                Encoding.UTF8.GetBytes(timestamp + "." + body)))
            .ToLowerInvariant();

        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sepay")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        message.Headers.Add("X-SePay-Timestamp", timestamp);
        message.Headers.Add("X-SePay-Signature", "sha256=" + signature);
        return await client.SendAsync(message);
    }
}

