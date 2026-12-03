using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Contracts.Reports;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Reports;

namespace SportsCenterManagement.Tests;

public sealed class FinanceReadinessTests
{
    [Fact]
    public async Task FreePlanRequiresStaffConfirmationActivatesOnceAndCollectsZero()
    {
        using var factory = TestApiFactory.Create();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var memberId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        db.Members.Add(new Member { MemberId = memberId, MemberNumber = "MB-FREE-AUDIT", FullName = "Free Plan Member", PhoneNumber = "0908888804", Status = "Active", CreatedAt = DateTime.UtcNow });
        db.Plans.Add(new Plan { PlanId = planId, Code = "FREE-AUDIT", Name = "Free introductory plan", Price = 0m, DurationValue = 1, DurationUnit = "Month", BenefitsJson = "[]", IsActive = true, CreatedAt = DateTime.UtcNow });
        db.Employees.Add(new Employee { EmployeeId = Guid.NewGuid(), EmployeeNumber = "EMP-FREE-AUDIT", UserId = "free-cashier", FullName = "Audit Cashier", PhoneNumber = "0908888805", Email = "free-cashier@example.test", Position = "Receptionist", Status = "Active", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var order = await scope.ServiceProvider.GetRequiredService<IOrderService>().CreateAsync(new CreateOrderRequest { MemberId = memberId, PlanId = planId }, "free-cashier", true, null, "free-order-key");
        Assert.True(order.Succeeded, order.Detail);
        Assert.Equal(0m, order.Order!.TotalAmount);
        var service = scope.ServiceProvider.GetRequiredService<IPaymentService>();
        var payment = await service.CreateAsync(new CreatePaymentRequest { OrderId = order.Order.OrderId }, "free-cashier", true, null, "free-payment-key");
        Assert.True(payment.Succeeded, payment.Detail);
        Assert.Equal("Pending", payment.Payment!.Status);
        Assert.Equal(0m, payment.Payment.Amount);
        var denied = await service.ConfirmCashAsync(payment.Payment.PaymentId, new CashConfirmationRequest { Amount = 0m }, "member-user", false, null);
        Assert.Equal(PaymentErrorCodes.Forbidden, denied.ErrorCode);
        Assert.Empty(await db.Memberships.ToListAsync());
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var result = await service.ConfirmCashAsync(payment.Payment.PaymentId, new CashConfirmationRequest { Amount = 0m }, "free-cashier", true, null);
            Assert.True(result.Succeeded, result.Detail);
            Assert.Equal(0m, result.Payment!.Amount);
            Assert.NotNull(result.Payment.ReceiptCode);
        }
        var membership = Assert.Single(await db.Memberships.ToListAsync());
        Assert.Equal("Active", membership.Status);
        Assert.Equal(0m, membership.PriceAtPurchase);
        Assert.Equal(payment.Payment.PaymentId, membership.PaymentId);
        var receipt = await service.GetReceiptAsync(payment.Payment.PaymentId, "free-cashier", true);
        Assert.True(receipt.Succeeded);
        Assert.Equal(0m, receipt.Receipt!.Amount);
        var report = await new ReportService(db).GetRevenueAsync(new RevenueReportQuery());
        Assert.True(report.Succeeded);
        Assert.Equal(0m, report.Value!.CollectedAmount);
        Assert.Equal(1, report.Value.SucceededCount);
        Assert.Single(await db.Payments.ToListAsync());
    }

    [Fact]
    public async Task ExpiredCompletedIdempotencyKeyCanBeReclaimedWithoutReplayingOldResult()
    {
        using var factory = TestApiFactory.Create();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        db.RequestKeys.Add(new RequestKeyRecord
        {
            RequestId = Guid.NewGuid(), UserId = "expired-actor", ApiPath = "/api/v1/orders",
            RequestKey = "expired-key", RequestHash = IdempotencyStore.Hash("old"), Status = "Completed",
            ResultCode = 201, ResultJson = "{\"orderId\":1}", CreatedAt = DateTime.UtcNow.AddDays(-2), ExpiresAt = DateTime.UtcNow.AddDays(-1),
        });
        await db.SaveChangesAsync();
        var claim = await new IdempotencyStore(db).ClaimAsync("expired-actor", "/api/v1/orders", "expired-key", IdempotencyStore.Hash("new"));
        Assert.Equal(IdempotencyOutcome.New, claim.Outcome);
        var row = Assert.Single(await db.RequestKeys.ToListAsync());
        Assert.Equal(IdempotencyStore.Hash("new"), row.RequestHash);
        Assert.Equal("Processing", row.Status);
        Assert.Null(row.ResultJson);
    }

    [Fact]
    public async Task ExpiredProcessingKeyDoesNotAuthorizeASecondFinancialOperation()
    {
        using var factory = TestApiFactory.Create();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var hash = IdempotencyStore.Hash("in-flight");
        db.RequestKeys.Add(new RequestKeyRecord { RequestId = Guid.NewGuid(), UserId = "processing-actor", ApiPath = "/api/v1/payments", RequestKey = "processing-key", RequestHash = hash, Status = "Processing", CreatedAt = DateTime.UtcNow.AddDays(-2), ExpiresAt = DateTime.UtcNow.AddDays(-1) });
        await db.SaveChangesAsync();
        var claim = await new IdempotencyStore(db).ClaimAsync("processing-actor", "/api/v1/payments", "processing-key", hash);
        Assert.Equal(IdempotencyOutcome.InProgress, claim.Outcome);
        Assert.Single(await db.RequestKeys.ToListAsync());
    }
}
