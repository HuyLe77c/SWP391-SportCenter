using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class PaymentServiceTests
{
    private static readonly Guid ReceiverId = Guid.NewGuid();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task OrderAndCashPaymentActivateTheMembership()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 800000m);

        var order = await provider.GetRequiredService<IOrderService>().CreateAsync(
            new CreateOrderRequest { MemberId = member.MemberId, PlanId = plan.PlanId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);

        Assert.True(order.Succeeded, $"{order.ErrorCode}: {order.Detail}");
        Assert.Equal("PendingPayment", order.Order!.Status);
        Assert.Equal(800000m, order.Order.TotalAmount);
        Assert.Equal(0m, order.Order.DiscountAmount);

        var payments = provider.GetRequiredService<IPaymentService>();
        var created = await payments.CreateAsync(
            new CreatePaymentRequest { OrderId = order.Order.OrderId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);

        Assert.True(created.Succeeded, $"{created.ErrorCode}: {created.Detail}");
        Assert.Equal("Pending", created.Payment!.Status);
        Assert.Equal(800000m, created.Payment.Amount);
        Assert.Null(created.Payment.ReceiptCode);

        var confirmed = await payments.ConfirmCashAsync(
            created.Payment.PaymentId,
            new CashConfirmationRequest { Amount = 800000m },
            "receiver-user",
            isStaff: true,
            ipAddress: "203.0.113.11");

        Assert.True(confirmed.Succeeded, $"{confirmed.ErrorCode}: {confirmed.Detail}");
        Assert.Equal("Succeeded", confirmed.Payment!.Status);
        Assert.NotNull(confirmed.Payment.PaidAt);
        Assert.StartsWith("RC-", confirmed.Payment.ReceiptCode);
        Assert.Equal(ReceiverId, confirmed.Payment.ReceivedByEmployeeId);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var storedOrder = await db.Orders.AsNoTracking().SingleAsync();
        var membership = await db.Memberships.AsNoTracking().SingleAsync();
        Assert.Equal("Paid", storedOrder.Status);
        Assert.Equal("Active", membership.Status);
        Assert.Equal(confirmed.Payment.PaymentId, membership.PaymentId);
        Assert.Equal(800000m, membership.PriceAtPurchase);
        Assert.Contains(await db.ChangeHistory.ToListAsync(), record => record.Action == "ConfirmCashPayment");

        var receipt = await payments.GetReceiptAsync(confirmed.Payment.PaymentId, "receiver-user", isStaff: true);
        Assert.True(receipt.Succeeded);
        Assert.Equal("InternalReceipt", receipt.Receipt!.DocumentType);
        Assert.Equal(confirmed.Payment.ReceiptCode, receipt.Receipt.ReceiptCode);
        Assert.Equal(800000m, receipt.Receipt.Amount);
    }

    [Fact]
    public async Task CashConfirmationRejectsAWrongAmountAndKeepsThePaymentPending()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 800000m);
        var (order, payment) = await CreatePendingPaymentAsync(provider, member, plan);

        var result = await provider.GetRequiredService<IPaymentService>().ConfirmCashAsync(
            payment.PaymentId,
            new CashConfirmationRequest { Amount = 700000m },
            "receiver-user",
            isStaff: true,
            ipAddress: null);

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentErrorCodes.PaymentAmountMismatch, result.ErrorCode);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        Assert.Equal("Pending", (await db.Payments.AsNoTracking().SingleAsync()).Status);
        Assert.Empty(await db.Memberships.ToListAsync());
        Assert.Equal("PendingPayment", (await db.Orders.AsNoTracking().SingleAsync(item => item.OrderId == order.OrderId)).Status);
    }

    [Fact]
    public async Task RepeatingTheCashConfirmationReturnsTheSameResult()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 800000m);
        var (_, payment) = await CreatePendingPaymentAsync(provider, member, plan);
        var payments = provider.GetRequiredService<IPaymentService>();

        var first = await payments.ConfirmCashAsync(
            payment.PaymentId,
            new CashConfirmationRequest { Amount = 800000m },
            "receiver-user",
            isStaff: true,
            ipAddress: null);
        var second = await payments.ConfirmCashAsync(
            payment.PaymentId,
            new CashConfirmationRequest { Amount = 800000m },
            "receiver-user",
            isStaff: true,
            ipAddress: null);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(first.Payment!.PaymentId, second.Payment!.PaymentId);
        Assert.Equal(first.Payment.ReceiptCode, second.Payment.ReceiptCode);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        Assert.Single(await db.Payments.ToListAsync());
        Assert.Single(await db.Memberships.ToListAsync());
    }

    [Fact]
    public async Task MemberCannotReceiveCashAndSeesOnlyTheirOwnPayment()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 800000m);
        var (_, payment) = await CreatePendingPaymentAsync(provider, member, plan);
        var payments = provider.GetRequiredService<IPaymentService>();

        var forbidden = await payments.ConfirmCashAsync(
            payment.PaymentId,
            new CashConfirmationRequest { Amount = 800000m },
            "member-user",
            isStaff: false,
            ipAddress: null);
        var foreignRead = await payments.GetAsync(payment.PaymentId, "other-user", isStaff: false);
        var ownRead = await payments.GetAsync(payment.PaymentId, "member-user", isStaff: false);

        Assert.Equal(PaymentErrorCodes.Forbidden, forbidden.ErrorCode);
        Assert.Equal(PaymentErrorCodes.Forbidden, foreignRead.ErrorCode);
        Assert.True(ownRead.Succeeded);
    }

    [Fact]
    public async Task ReconciliationCountsOnlySucceededMoneyAsCollected()
    {
        await using var provider = BuildProvider();
        var paidMember = await AddMemberAsync(provider, "0901234567", null);
        var pendingMember = await AddMemberAsync(provider, "0907654321", null);
        var plan = await AddPlanAsync(provider, 500000m);
        var (_, payment) = await CreatePendingPaymentAsync(provider, paidMember, plan);
        await provider.GetRequiredService<IPaymentService>().ConfirmCashAsync(
            payment.PaymentId,
            new CashConfirmationRequest { Amount = 500000m },
            "receiver-user",
            isStaff: true,
            ipAddress: null);

        var pendingOrder = await provider.GetRequiredService<IOrderService>().CreateAsync(
            new CreateOrderRequest { MemberId = pendingMember.MemberId, PlanId = plan.PlanId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);
        Assert.True(pendingOrder.Succeeded, $"{pendingOrder.ErrorCode}: {pendingOrder.Detail}");
        var pendingPayment = await provider.GetRequiredService<IPaymentService>().CreateAsync(
            new CreatePaymentRequest { OrderId = pendingOrder.Order!.OrderId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);
        Assert.True(pendingPayment.Succeeded);

        var page = await provider.GetRequiredService<IPaymentService>().ListAsync(
            new PaymentQuery { Page = 1, PageSize = 20 },
            "manager-user",
            isStaff: true);

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(1, page.SucceededCount);
        Assert.Equal(1, page.PendingCount);
        Assert.Equal(0, page.FailedCount);
        Assert.Equal(500000m, page.TotalCollectedAmount);
    }

    [Fact]
    public async Task OrderIsPricedFromThePlanAndRejectsAnInactivePlan()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", null);
        var inactivePlan = await AddPlanAsync(provider, 500000m, isActive: false);

        var result = await provider.GetRequiredService<IOrderService>().CreateAsync(
            new CreateOrderRequest { MemberId = member.MemberId, PlanId = inactivePlan.PlanId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentErrorCodes.PlanInactive, result.ErrorCode);
        Assert.Empty(await provider.GetRequiredService<SportsCenterDbContext>().Orders.ToListAsync());
    }

    [Fact]
    public async Task OrderIsRejectedWhenTheMemberAlreadyHasACurrentMembership()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", null);
        var plan = await AddPlanAsync(provider, 500000m);
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        db.Memberships.Add(new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-CURRENT-1",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = Guid.NewGuid(),
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = DateTime.UtcNow.AddDays(-1),
            EndAt = DateTime.UtcNow.AddDays(29),
            Status = "Active",
            CreatedAt = DateTime.UtcNow.AddDays(-1),
        });
        await db.SaveChangesAsync();

        var result = await provider.GetRequiredService<IOrderService>().CreateAsync(
            new CreateOrderRequest { MemberId = member.MemberId, PlanId = plan.PlanId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);

        Assert.False(result.Succeeded);
        Assert.Equal(PaymentErrorCodes.MembershipAlreadyActive, result.ErrorCode);
    }

    [Fact]
    public async Task IdempotencyKeyReturnsTheFirstPaymentInsteadOfASecondOne()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 500000m);
        var order = await provider.GetRequiredService<IOrderService>().CreateAsync(
            new CreateOrderRequest { MemberId = member.MemberId, PlanId = plan.PlanId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);
        var payments = provider.GetRequiredService<IPaymentService>();
        var request = new CreatePaymentRequest { OrderId = order.Order!.OrderId };

        var first = await payments.CreateAsync(request, "receiver-user", true, null, "payment-key-1");
        var second = await payments.CreateAsync(request, "receiver-user", true, null, "payment-key-1");

        Assert.True(first.Succeeded, $"{first.ErrorCode}: {first.Detail}");
        Assert.True(second.Succeeded, $"{second.ErrorCode}: {second.Detail}");
        Assert.True(second.Replayed);
        Assert.Equal(first.Payment!.PaymentId, second.Payment!.PaymentId);
        Assert.Single(await provider.GetRequiredService<SportsCenterDbContext>().Payments.ToListAsync());
    }

    private static async Task<(OrderResponse Order, PaymentResponse Payment)> CreatePendingPaymentAsync(
        ServiceProvider provider,
        Member member,
        Plan plan)
    {
        var order = await provider.GetRequiredService<IOrderService>().CreateAsync(
            new CreateOrderRequest { MemberId = member.MemberId, PlanId = plan.PlanId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);
        Assert.True(order.Succeeded, $"{order.ErrorCode}: {order.Detail}");

        var payment = await provider.GetRequiredService<IPaymentService>().CreateAsync(
            new CreatePaymentRequest { OrderId = order.Order!.OrderId },
            "receiver-user",
            isStaff: true,
            ipAddress: null,
            idempotencyKey: null);
        Assert.True(payment.Succeeded, $"{payment.ErrorCode}: {payment.Detail}");
        return (order.Order, payment.Payment!);
    }

    [Fact]
    public async Task CashConfirmationPublishesPaymentAndMembershipNotificationsOnce()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 800000m);
        var (_, payment) = await CreatePendingPaymentAsync(provider, member, plan);
        var payments = provider.GetRequiredService<IPaymentService>();

        var first = await payments.ConfirmCashAsync(
            payment.PaymentId,
            new CashConfirmationRequest { Amount = 800000m },
            "receiver-user",
            isStaff: true,
            ipAddress: null);

        Assert.True(first.Succeeded, $"{first.ErrorCode}: {first.Detail}");

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var notifications = await db.Messages.AsNoTracking()
            .Where(row => row.MessageType == "Notification" && row.RecipientUserId == "member-user")
            .ToListAsync();

        Assert.Equal(2, notifications.Count);
        Assert.Contains(notifications, row =>
            row.Category == NotificationTypes.PaymentSucceeded && row.RelatedId == payment.PaymentId);
        Assert.Contains(notifications, row =>
            row.Category == NotificationTypes.MembershipActivated && row.RelatedType == "Membership");

        // Retrying the confirmation returns the first result and must not add a second message.
        var retry = await payments.ConfirmCashAsync(
            payment.PaymentId,
            new CashConfirmationRequest { Amount = 800000m },
            "receiver-user",
            isStaff: true,
            ipAddress: null);

        Assert.True(retry.Succeeded);
        Assert.Equal(
            2,
            await db.Messages.CountAsync(row =>
                row.MessageType == "Notification" && row.RecipientUserId == "member-user"));
    }

    private static async Task<Member> AddMemberAsync(
        ServiceProvider provider,
        string phoneNumber,
        string? userId)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var member = new Member
        {
            MemberId = Guid.NewGuid(),
            MemberNumber = $"MB-TEST-{phoneNumber}",
            UserId = userId,
            FullName = "Member Test",
            PhoneNumber = phoneNumber,
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        return member;
    }

    private static async Task<Plan> AddPlanAsync(
        ServiceProvider provider,
        decimal price,
        bool isActive = true)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var plan = new Plan
        {
            PlanId = Guid.NewGuid(),
            Code = $"PLAN-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            Name = "Monthly",
            Price = price,
            DurationValue = 1,
            DurationUnit = "Month",
            BenefitsJson = JsonSerializer.Serialize(
                new[] { new BenefitDefinition { Type = "GroupClass", IsUnlimited = true } },
                JsonOptions),
            IsActive = isActive,
            CreatedAt = DateTime.UtcNow,
        };
        db.Plans.Add(plan);
        await db.SaveChangesAsync();
        return plan;
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var databaseName = Guid.NewGuid().ToString("N");
        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseInMemoryDatabase(databaseName));
        services.AddScoped<AuditWriter>();
        services.AddScoped<NotificationPublisher>();
        services.AddScoped<IdempotencyStore>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IPaymentService, PaymentService>();

        var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        db.Employees.Add(new Employee
        {
            EmployeeId = ReceiverId,
            EmployeeNumber = "EMP-TEST-RECEIVER",
            UserId = "receiver-user",
            FullName = "Cashier",
            PhoneNumber = "0909999999",
            Email = "cashier@example.test",
            Position = "Receptionist",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        });
        db.SaveChanges();
        return provider;
    }
}
