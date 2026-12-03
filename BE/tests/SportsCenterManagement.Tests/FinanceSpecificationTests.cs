using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Support;
using SportsCenterManagement.Application.Contracts.Reports;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Reports;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class FinanceSpecificationTests
{
    // FIN-BLOCKED-ACTIVATION: §8.7 requires a valid member when activating rights.
    [Fact]
    public async Task CashConfirmationRechecksMemberStatusBeforeActivatingMembership()
    {
        using var factory = TestApiFactory.Create();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var memberId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        db.Members.Add(new Member
        {
            MemberId = memberId, MemberNumber = "MB-AUDIT-BLOCKED", FullName = "Blocked After Order",
            PhoneNumber = "0908888802", Status = "Blocked", CreatedAt = DateTime.UtcNow,
        });
        db.Plans.Add(new Plan
        {
            PlanId = planId, Code = "PLAN-AUDIT-BLOCKED", Name = "Audit Blocked Plan", Price = 250000m,
            DurationValue = 1, DurationUnit = "Month", IsActive = true, BenefitsJson = "[]", CreatedAt = DateTime.UtcNow,
        });
        db.Orders.Add(new Order
        {
            OrderId = orderId, OrderNumber = "ORD-AUDIT-BLOCKED", MemberId = memberId, PlanId = planId,
            OrderType = "Membership", Subtotal = 250000m, Status = "PendingPayment", CreatedAt = DateTime.UtcNow,
        });
        db.Payments.Add(new Payment
        {
            PaymentId = paymentId, PaymentNumber = "PAY-AUDIT-BLOCKED", MemberId = memberId,
            OrderId = orderId, Amount = 250000m, Status = "Pending", CreatedAt = DateTime.UtcNow,
        });
        db.Employees.Add(new Employee
        {
            EmployeeId = Guid.NewGuid(), EmployeeNumber = "EMP-AUDIT-BLOCKED", UserId = "audit-cashier",
            FullName = "Audit Cashier", PhoneNumber = "0908888803", Email = "audit-cashier@example.test",
            Position = "Receptionist", Status = "Active", CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<IPaymentService>();
        var result = await service.ConfirmCashAsync(paymentId, new CashConfirmationRequest { Amount = 250000m },
            "audit-cashier", true, null);
        Assert.False(result.Succeeded);
        Assert.Equal(PaymentErrorCodes.MemberInactive, result.ErrorCode);
        Assert.Equal("Pending", (await db.Payments.SingleAsync(x => x.PaymentId == paymentId)).Status);
        Assert.Equal("PendingPayment", (await db.Orders.SingleAsync(x => x.OrderId == orderId)).Status);
        Assert.Empty(await db.Memberships.Where(x => x.MemberId == memberId).ToListAsync());
    }

    // FIN-E2E: specification §14/15 cross-module HTTP, persisted outcomes and retry.
    [Fact]
    public async Task CashPurchaseEnforcesServerPriceOwnershipAndSingleRevenueRecognition()
    {
        using var factory = TestApiFactory.Create();
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "audit-cash-member@example.test", "Member");
        var cashier = await TestApiFactory.CreateUserAsync(factory, "audit-cash-manager@example.test", "CenterManager");
        var outsider = await TestApiFactory.CreateUserAsync(factory, "audit-cash-outsider@example.test", "Member");
        var memberId = await TestApiFactory.CreateMemberAsync(factory, memberUser.Id, "Audit Cash Member");
        var planId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Plans.Add(new Plan
            {
                PlanId = planId, Code = "PLAN-AUDIT-CASH", Name = "Audit Monthly", Price = 250000m,
                DurationValue = 1, DurationUnit = "Month", IsActive = true,
                BenefitsJson = "[{\"type\":\"GroupClass\",\"isUnlimited\":true}]", CreatedAt = DateTime.UtcNow,
            });
            db.Employees.Add(new Employee
            {
                EmployeeId = Guid.NewGuid(), EmployeeNumber = "EMP-AUDIT-CASH", UserId = cashier.Id,
                FullName = "Audit Cash Manager", Email = cashier.Email!, PhoneNumber = "0908888801",
                Position = "Manager", Status = "Active", CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }
        using var member = await TestApiFactory.ClientForAsync(factory, memberUser.Email!, TestApiFactory.Password);
        using var manager = await TestApiFactory.ClientForAsync(factory, cashier.Email!, TestApiFactory.Password);
        using var other = await TestApiFactory.ClientForAsync(factory, outsider.Email!, TestApiFactory.Password);
        var orderResponse = await member.PostAsJsonAsync("/api/v1/orders", new { planId, totalAmount = 1m, status = "Paid" });
        Assert.Equal(HttpStatusCode.Created, orderResponse.StatusCode);
        var order = await orderResponse.Content.ReadFromJsonAsync<OrderResponse>();
        Assert.NotNull(order);
        Assert.Equal(250000m, order.TotalAmount);
        Assert.Equal("PendingPayment", order.Status);
        var paymentResponse = await member.PostAsJsonAsync("/api/v1/payments", new
        {
            orderId = order.OrderId, amount = 1m, status = "Succeeded", method = "Cash",
        });
        Assert.Equal(HttpStatusCode.Created, paymentResponse.StatusCode);
        var payment = await paymentResponse.Content.ReadFromJsonAsync<PaymentResponse>();
        Assert.NotNull(payment);
        Assert.Equal(250000m, payment.Amount);
        Assert.Equal("Pending", payment.Status);
        var foreignPayment = await other.PostAsJsonAsync("/api/v1/payments", new { orderId = order.OrderId });
        Assert.Equal(HttpStatusCode.Forbidden, foreignPayment.StatusCode);
        using (var foreignError = JsonDocument.Parse(await foreignPayment.Content.ReadAsStringAsync()))
        {
            Assert.Equal(PaymentErrorCodes.Forbidden, foreignError.RootElement.GetProperty("code").GetString());
        }
        var forbiddenConfirmation = await member.PostAsJsonAsync($"/api/v1/payments/{payment.PaymentId}/cash-confirmation", new { amount = 250000m });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenConfirmation.StatusCode);
        var mismatch = await manager.PostAsJsonAsync($"/api/v1/payments/{payment.PaymentId}/cash-confirmation", new { amount = 1m });
        Assert.Equal(HttpStatusCode.Conflict, mismatch.StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            Assert.Empty(await db.Memberships.Where(x => x.MemberId == memberId).ToListAsync());
            Assert.Equal("Pending", (await db.Payments.SingleAsync(x => x.PaymentId == payment.PaymentId)).Status);
        }
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var confirmed = await manager.PostAsJsonAsync($"/api/v1/payments/{payment.PaymentId}/cash-confirmation", new { amount = 250000m });
            Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
            var value = await confirmed.Content.ReadFromJsonAsync<PaymentResponse>();
            Assert.Equal("Succeeded", value!.Status);
            Assert.NotNull(value.ReceiptCode);
        }
        var receipt = await member.GetAsync($"/api/v1/receipts/{payment.PaymentId}");
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        var receiptValue = await receipt.Content.ReadFromJsonAsync<ReceiptResponse>();
        Assert.Equal(order.OrderId, receiptValue!.OrderId);
        Assert.Equal(250000m, receiptValue.Amount);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/v1/payments/{payment.PaymentId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"/api/v1/receipts/{payment.PaymentId}")).StatusCode);
        var reportResponse = await manager.GetAsync("/api/v1/reports/revenue");
        Assert.Equal(HttpStatusCode.OK, reportResponse.StatusCode);
        var report = await reportResponse.Content.ReadFromJsonAsync<RevenueReportResponse>();
        Assert.Equal(250000m, report!.CollectedAmount);
        Assert.Equal(1, report.SucceededCount);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var membership = Assert.Single(await db.Memberships.Where(x => x.MemberId == memberId).ToListAsync());
            Assert.Equal(payment.PaymentId, membership.PaymentId);
            Assert.Equal(250000m, membership.PriceAtPurchase);
            Assert.Equal("Active", membership.Status);
            Assert.Equal("Paid", (await db.Orders.SingleAsync(x => x.OrderId == order.OrderId)).Status);
            Assert.Single(await db.Payments.Where(x => x.Status == "Succeeded").ToListAsync());
        }
    }

    // FIN-REPORT-MAX; DOCX §15.8: supported date filters must not produce unhandled errors.
    [Fact]
    public async Task ReportRejectsAnUnrepresentableExclusiveUpperDate()
    {
        using var factory = TestApiFactory.Create();
        using var scope = factory.Services.CreateScope();
        var reports = new ReportService(scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>());
        var result = await reports.GetRevenueAsync(new RevenueReportQuery
        {
            From = new DateOnly(9999, 12, 1),
            To = DateOnly.MaxValue,
        });
        Assert.False(result.Succeeded);
        Assert.Equal(ReportErrorCodes.PeriodInvalid, result.ErrorCode);
    }

    // FIN-SUPPORT-LINK; DOCX §16.2 S01769: payment support requires a linked payment.
    [Theory]
    [InlineData(null)]
    [InlineData("Order")]
    [InlineData("Payment")]
    public async Task PaymentSupportRejectsMissingOrWrongBusinessLink(string? relatedType)
    {
        using var factory = TestApiFactory.Create();
        var user = await TestApiFactory.CreateUserAsync(factory, "audit-payment-support@example.test", "Member");
        await TestApiFactory.CreateMemberAsync(factory, user.Id, "Audit Payment Member");
        using var client = await TestApiFactory.ClientForAsync(factory, user.Email!, TestApiFactory.Password);
        var response = await client.PostAsJsonAsync("/api/v1/support-requests", new
        {
            category = "Payment",
            subject = "Cannot reconcile receipt",
            description = "Please investigate the membership payment record.",
            relatedType,
            relatedId = (Guid?)null,
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(SupportErrorCodes.RelatedResourceInvalid, json.RootElement.GetProperty("code").GetString());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await db.Messages.Where(x => x.MessageType == "SupportRequest").ToListAsync());
        Assert.Empty(await db.Messages.Where(x => x.Category == "NOTI-012").ToListAsync());
    }

    // FIN-STATE-LEAK; DOCX §16.2 S01766: handler assignment scope precedes replay response.
    [Fact]
    public async Task UnassignedReceptionistCannotReadRequestByRepeatingItsCurrentStatus()
    {
        using var factory = TestApiFactory.Create();
        var user = await TestApiFactory.CreateUserAsync(factory, "audit-unassigned@example.test", "Receptionist");
        var requestId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Messages.Add(new Message
            {
                MessageId = requestId,
                MessageType = "SupportRequest",
                Code = "SUP-AUDIT-SCOPE",
                Subject = "Private payment support",
                Body = "Private details of a request assigned to someone else.",
                Status = "InProgress",
                AssignedToUserId = "another-handler",
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }
        using var client = await TestApiFactory.ClientForAsync(factory, user.Email!, TestApiFactory.Password);
        var response = await client.PostAsJsonAsync($"/api/v1/support-requests/{requestId}/status", new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(SupportErrorCodes.Forbidden, json.RootElement.GetProperty("code").GetString());
        Assert.DoesNotContain("Private details", await response.Content.ReadAsStringAsync());
    }

    // FIN-IDEMPOTENCY; DOCX §20.8 S02249/S02251/S02252.
    [Fact]
    public async Task IdempotencyReplayIsScopedToActorEndpointAndPayload()
    {
        using var factory = TestApiFactory.Create();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var store = new IdempotencyStore(db);
        var hash = IdempotencyStore.Hash("{\"planId\":1}");
        var first = await store.ClaimAsync("audit-actor", "/api/v1/orders", "audit-replay-key", hash);
        Assert.Equal(IdempotencyOutcome.New, first.Outcome);
        await store.CompleteAsync(first, 201, "{\"orderId\":42}");
        var replay = await store.ClaimAsync("audit-actor", "/api/v1/orders", "audit-replay-key", hash);
        Assert.Equal(IdempotencyOutcome.Replay, replay.Outcome);
        Assert.Equal(201, replay.ResultCode);
        Assert.Equal("{\"orderId\":42}", replay.ResultJson);
        var conflict = await store.ClaimAsync("audit-actor", "/api/v1/orders", "audit-replay-key", IdempotencyStore.Hash("different"));
        Assert.Equal(IdempotencyOutcome.Conflict, conflict.Outcome);
        var otherActor = await store.ClaimAsync("audit-other", "/api/v1/orders", "audit-replay-key", hash);
        var otherPath = await store.ClaimAsync("audit-actor", "/api/v1/payments", "audit-replay-key", hash);
        Assert.Equal(IdempotencyOutcome.New, otherActor.Outcome);
        Assert.Equal(IdempotencyOutcome.New, otherPath.Outcome);
        Assert.Equal(3, await db.RequestKeys.CountAsync());
    }
}
