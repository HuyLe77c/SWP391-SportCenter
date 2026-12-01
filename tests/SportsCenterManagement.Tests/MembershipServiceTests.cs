using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Memberships;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Plans;

namespace SportsCenterManagement.Tests;

public sealed class MembershipServiceTests
{
    private static readonly Guid ReceiverId = Guid.NewGuid();
    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions =
        new(System.Text.Json.JsonSerializerDefaults.Web);

    [Fact]
    public async Task PurchaseCreatesOrderPaymentAndActiveMembership()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 800000m, 1, "Month", "GroupClass");

        var result = await provider.GetRequiredService<IMembershipService>().PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            "203.0.113.11");

        Assert.True(result.Succeeded, $"{result.ErrorCode}: {result.Detail}");
        Assert.Equal("Active", result.Membership!.Status);
        Assert.Equal("Monthly", result.Membership.PlanName);
        Assert.Equal(800000m, result.Membership.PriceAtPurchase);
        Assert.Single(result.Membership.Benefits);
        Assert.True(result.Membership.EndAt > result.Membership.StartAt.AddMonths(1).AddMinutes(-1));
        Assert.StartsWith("MBR-", result.Membership.MembershipNumber);

        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var payment = await db.Payments.SingleAsync();
        var order = await db.Orders.SingleAsync();
        Assert.Equal("Succeeded", payment.Status);
        Assert.Equal("Cash", payment.Method);
        Assert.Equal(ReceiverId, payment.ReceivedBy);
        Assert.Equal("Paid", order.Status);
        Assert.Equal(800000m, order.Subtotal);
        Assert.Equal(result.Membership.PaymentId, payment.PaymentId);
        Assert.Contains(await db.ChangeHistory.ToListAsync(), record => record.Action == "PurchaseMembership");
    }

    [Fact]
    public async Task PurchaseUsesDayDurationAndSnapshotBenefits()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 50000m, 7, "Day", "GymAccess");

        var result = await provider.GetRequiredService<IMembershipService>().PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        Assert.True(result.Succeeded);
        var days = (result.Membership!.EndAt - result.Membership.StartAt).TotalDays;
        Assert.InRange(days, 6.99, 7.01);
        Assert.Equal("GymAccess", Assert.Single(result.Membership.Benefits).Type);
    }

    [Fact]
    public async Task PurchaseRejectsInactivePlan()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess", isActive: false);

        var result = await provider.GetRequiredService<IMembershipService>().PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(MembershipErrorCodes.PlanInactive, result.ErrorCode);
    }

    [Fact]
    public async Task PurchaseRejectsSecondCurrentMembership()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var service = provider.GetRequiredService<IMembershipService>();
        var first = await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);
        Assert.True(first.Succeeded, $"{first.ErrorCode}: {first.Detail}");

        var second = await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        Assert.False(second.Succeeded);
        Assert.Equal(MembershipErrorCodes.MembershipAlreadyActive, second.ErrorCode);
    }

    [Fact]
    public async Task PurchaseRejectsBlockedMember()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user", status: "Blocked");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");

        var result = await provider.GetRequiredService<IMembershipService>().PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(MembershipErrorCodes.MemberInactive, result.ErrorCode);
    }

    [Fact]
    public async Task PurchaseNeedsACashReceiver()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var service = provider.GetRequiredService<IMembershipService>();

        var withoutReceiver = await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId },
            "unknown-user",
            null);

        Assert.False(withoutReceiver.Succeeded);
        Assert.Equal(MembershipErrorCodes.ReceiverRequired, withoutReceiver.ErrorCode);
    }

    [Fact]
    public async Task PlanPriceChangeKeepsPurchasedSnapshot()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var memberships = provider.GetRequiredService<IMembershipService>();
        var purchased = await memberships.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        var plans = provider.GetRequiredService<IPlanService>();
        var updated = await plans.UpdateAsync(
            plan.PlanId,
            new UpdatePlanRequest { Price = 250000m, Name = "Monthly Deluxe" },
            "manager-id",
            null);

        Assert.True(updated.Succeeded);
        Assert.Equal(250000m, updated.Plan!.Price);

        var stored = await provider.GetRequiredService<SportsCenterDbContext>()
            .Memberships.AsNoTracking().SingleAsync();
        Assert.Equal(100000m, stored.PriceAtPurchase);
        Assert.Equal("Monthly", stored.PlanNameAtPurchase);
        Assert.Equal(purchased.Membership!.MembershipId, stored.MembershipId);
    }

    [Fact]
    public async Task EntitlementReportsIncludedAndMissingBenefits()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GroupClass");
        var service = provider.GetRequiredService<IMembershipService>();
        await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        var included = await service.CheckEntitlementAsync(member.MemberId, "GroupClass");
        var missing = await service.CheckEntitlementAsync(member.MemberId, "PersonalTraining");
        var any = await service.CheckEntitlementAsync(member.MemberId, null);

        Assert.True(included.Allowed);
        Assert.False(missing.Allowed);
        Assert.True(any.Allowed);
    }

    [Fact]
    public async Task EntitlementCountsRemainingLimitedAllowance()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var now = DateTime.UtcNow;
        var plan = new Plan
        {
            PlanId = Guid.NewGuid(),
            Code = "PLAN-LIMITED",
            Name = "Four classes",
            Price = 100000m,
            DurationValue = 1,
            DurationUnit = "Month",
            BenefitsJson = System.Text.Json.JsonSerializer.Serialize(
                new[] { new BenefitDefinition { Type = "GroupClass", Value = 1, Unit = "Session" } },
                JsonOptions),
            IsActive = true,
            CreatedAt = now,
        };
        var membership = new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-LIMITED-1",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = Guid.NewGuid(),
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = now.AddDays(-1),
            EndAt = now.AddDays(29),
            Status = "Active",
            CreatedAt = now.AddDays(-1),
        };
        var session = new ClassSession
        {
            SessionId = Guid.NewGuid(),
            ClassId = Guid.NewGuid(),
            StartAt = now.AddDays(2),
            EndAt = now.AddDays(2).AddHours(1),
            Capacity = 10,
            Status = "Open",
            CreatedAt = now,
        };
        var booking = new Booking
        {
            BookingId = Guid.NewGuid(),
            BookingNumber = "BK-LIMITED-1",
            SessionId = session.SessionId,
            MemberId = member.MemberId,
            MembershipId = membership.MembershipId,
            Status = "Confirmed",
            BookedAt = now,
        };
        db.Plans.Add(plan);
        db.Memberships.Add(membership);
        db.ClassSessions.Add(session);
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();

        var service = provider.GetRequiredService<IMembershipService>();
        var exhausted = await service.CheckEntitlementAsync(member.MemberId, "GroupClass");

        booking.Status = "Cancelled";
        booking.CancelledAt = now;
        booking.CancelledBy = "member-user";
        booking.CancellationReason = "Plan changed";
        await db.SaveChangesAsync();
        var released = await service.CheckEntitlementAsync(member.MemberId, "GroupClass");

        Assert.False(exhausted.Allowed);
        Assert.Contains("allowance", exhausted.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.True(released.Allowed);
    }

    [Fact]
    public async Task SuspendedMembershipBlocksEntitlement()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var paymentId = Guid.NewGuid();
        db.Memberships.Add(new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-TEST-1",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = paymentId,
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = DateTime.UtcNow.AddDays(-1),
            EndAt = DateTime.UtcNow.AddDays(29),
            Status = "Suspended",
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var result = await provider.GetRequiredService<IMembershipService>()
            .CheckEntitlementAsync(member.MemberId, "GymAccess");

        Assert.False(result.Allowed);
        Assert.Equal("Suspended", result.MembershipStatus);
    }

    [Fact]
    public async Task MemberReadsOwnMembershipOnly()
    {
        await using var provider = BuildProvider();
        var owner = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var service = provider.GetRequiredService<IMembershipService>();
        var purchased = await service.PurchaseAsync(
            owner.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        var own = await service.GetAsync(purchased.Membership!.MembershipId, "member-user", false);
        var foreign = await service.GetAsync(purchased.Membership.MembershipId, "other-user", false);
        var staff = await service.GetAsync(purchased.Membership.MembershipId, "manager-id", true);

        Assert.True(own.Succeeded);
        Assert.Equal(MembershipErrorCodes.Forbidden, foreign.ErrorCode);
        Assert.True(staff.Succeeded);
    }

    [Fact]
    public async Task PauseSuspendsTheMembershipAndBlocksEntitlement()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var service = provider.GetRequiredService<IMembershipService>();
        var purchased = await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);
        var start = DateTime.UtcNow;

        var paused = await service.PauseAsync(
            purchased.Membership!.MembershipId,
            new PauseMembershipRequest
            {
                PauseStartAt = start,
                PauseEndAt = start.AddDays(5),
                Reason = "Injury recovery",
            },
            "manager-id",
            null);
        var entitlement = await service.CheckEntitlementAsync(member.MemberId, "GymAccess");

        Assert.True(paused.Succeeded);
        Assert.Equal("Suspended", paused.Membership!.Status);
        Assert.Equal(start, paused.Membership.PauseStartAt);
        Assert.False(entitlement.Allowed);
        Assert.Equal("Suspended", entitlement.MembershipStatus);
    }

    [Fact]
    public async Task PauseRejectsWindowsLongerThanThirtyDays()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var service = provider.GetRequiredService<IMembershipService>();
        var purchased = await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);
        var start = DateTime.UtcNow;

        var result = await service.PauseAsync(
            purchased.Membership!.MembershipId,
            new PauseMembershipRequest
            {
                PauseStartAt = start,
                PauseEndAt = start.AddDays(31),
                Reason = "Too long",
            },
            "manager-id",
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(MembershipErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task ResumeRestoresAnActiveMembership()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var service = provider.GetRequiredService<IMembershipService>();
        var purchased = await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);
        var start = DateTime.UtcNow;
        await service.PauseAsync(
            purchased.Membership!.MembershipId,
            new PauseMembershipRequest { PauseStartAt = start, PauseEndAt = start.AddDays(2), Reason = "Rest" },
            "manager-id",
            null);

        var resumed = await service.ResumeAsync(purchased.Membership.MembershipId, "manager-id", null);

        Assert.True(resumed.Succeeded);
        Assert.Equal("Active", resumed.Membership!.Status);
        Assert.Null(resumed.Membership.PauseStartAt);
        Assert.True((await service.CheckEntitlementAsync(member.MemberId, "GymAccess")).Allowed);
    }

    [Fact]
    public async Task CancelKeepsThePaymentAndStoresTheReason()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var service = provider.GetRequiredService<IMembershipService>();
        var purchased = await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        var cancelled = await service.CancelAsync(
            purchased.Membership!.MembershipId,
            new CancelMembershipRequest { Reason = "Member relocated" },
            "manager-id",
            null);

        Assert.True(cancelled.Succeeded);
        Assert.Equal("Cancelled", cancelled.Membership!.Status);
        Assert.Equal("Member relocated", cancelled.Membership.CancellationReason);
        Assert.NotNull(cancelled.Membership.CancelledAt);
        Assert.Equal(1, await provider.GetRequiredService<SportsCenterDbContext>().Payments.CountAsync());
    }

    [Fact]
    public async Task CancelRejectsAnExpiredMembership()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var membership = new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-EXPIRED-1",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = Guid.NewGuid(),
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = DateTime.UtcNow.AddMonths(-2),
            EndAt = DateTime.UtcNow.AddMonths(-1),
            Status = "Expired",
            CreatedAt = DateTime.UtcNow.AddMonths(-2),
        };
        db.Memberships.Add(membership);
        await db.SaveChangesAsync();

        var result = await provider.GetRequiredService<IMembershipService>().CancelAsync(
            membership.MembershipId,
            new CancelMembershipRequest { Reason = "Too late" },
            "manager-id",
            null);

        Assert.False(result.Succeeded);
        Assert.Equal(MembershipErrorCodes.ValidationError, result.ErrorCode);
    }

    [Fact]
    public async Task ExpireDueOnlyMarksDueActiveMembershipsOnce()
    {
        await using var provider = BuildProvider();
        var dueMember = await AddMemberAsync(provider, "0901111111", null);
        var activeMember = await AddMemberAsync(provider, "0902222222", null);
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        db.Memberships.AddRange(
            new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-DUE-1",
                MemberId = dueMember.MemberId,
                PlanId = plan.PlanId,
                PaymentId = Guid.NewGuid(),
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = DateTime.UtcNow.AddMonths(-1),
                EndAt = DateTime.UtcNow.AddMinutes(-1),
                Status = "Active",
                CreatedAt = DateTime.UtcNow.AddMonths(-1),
            },
            new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-ACTIVE-1",
                MemberId = activeMember.MemberId,
                PlanId = plan.PlanId,
                PaymentId = Guid.NewGuid(),
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = DateTime.UtcNow,
                EndAt = DateTime.UtcNow.AddDays(30),
                Status = "Active",
                CreatedAt = DateTime.UtcNow,
            });
        await db.SaveChangesAsync();
        var service = provider.GetRequiredService<IMembershipService>();

        var firstRun = await service.ExpireDueAsync(DateTime.UtcNow);
        var secondRun = await service.ExpireDueAsync(DateTime.UtcNow);

        Assert.Equal(1, firstRun);
        Assert.Equal(0, secondRun);
        Assert.Equal("Expired", (await db.Memberships.AsNoTracking()
            .SingleAsync(item => item.MembershipNumber == "MBR-DUE-1")).Status);
        Assert.Equal("Active", (await db.Memberships.AsNoTracking()
            .SingleAsync(item => item.MembershipNumber == "MBR-ACTIVE-1")).Status);
    }

    [Fact]
    public async Task ResumeRejectsAMembershipWhoseTermAlreadyEnded()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var now = DateTime.UtcNow;
        var membership = new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-ENDED-PAUSE",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = Guid.NewGuid(),
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = now.AddMonths(-2),
            EndAt = now.AddMinutes(-1),
            Status = "Suspended",
            PauseStartAt = now.AddDays(-10),
            PauseEndAt = now.AddDays(-3),
            PauseReason = "Injury",
            PauseApprovedBy = "manager-user",
            PauseApprovedAt = now.AddDays(-10),
            CreatedAt = now.AddMonths(-2),
        };
        db.Memberships.Add(membership);
        await db.SaveChangesAsync();

        var result = await provider.GetRequiredService<IMembershipService>()
            .ResumeAsync(membership.MembershipId, "manager-user", null);

        Assert.False(result.Succeeded);
        Assert.Equal(MembershipErrorCodes.ValidationError, result.ErrorCode);
        Assert.Equal(
            "Suspended",
            (await db.Memberships.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task ExpiryRunPublishesExpiredAndExpiringWarningsOnce()
    {
        await using var provider = BuildProvider();
        var dueMember = await AddMemberAsync(provider, "0901111111", "due-user");
        var soonMember = await AddMemberAsync(provider, "0902222222", "soon-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        db.Memberships.AddRange(
            new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-DUE-NOTIFY",
                MemberId = dueMember.MemberId,
                PlanId = plan.PlanId,
                PaymentId = Guid.NewGuid(),
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = DateTime.UtcNow.AddMonths(-1),
                EndAt = DateTime.UtcNow.AddMinutes(-1),
                Status = "Active",
                CreatedAt = DateTime.UtcNow.AddMonths(-1),
            },
            new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-SOON-NOTIFY",
                MemberId = soonMember.MemberId,
                PlanId = plan.PlanId,
                PaymentId = Guid.NewGuid(),
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = DateTime.UtcNow.AddMonths(-1),
                EndAt = DateTime.UtcNow.AddDays(3),
                Status = "Active",
                CreatedAt = DateTime.UtcNow.AddMonths(-1),
            });
        await db.SaveChangesAsync();
        var service = provider.GetRequiredService<IMembershipService>();

        await service.ExpireDueAsync(DateTime.UtcNow);
        await service.ExpireDueAsync(DateTime.UtcNow);

        var notifications = await db.Messages.AsNoTracking()
            .Where(row => row.MessageType == "Notification")
            .ToListAsync();

        Assert.Equal(2, notifications.Count);
        Assert.Single(notifications, row =>
            row.Category == NotificationTypes.MembershipExpired && row.RecipientUserId == "due-user");
        Assert.Single(notifications, row =>
            row.Category == NotificationTypes.MembershipExpiring && row.RecipientUserId == "soon-user");
    }

    [Fact]
    public async Task RenewWhileActiveSchedulesTheNextTerm()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var service = provider.GetRequiredService<IMembershipService>();
        var purchased = await service.PurchaseAsync(
            member.MemberId,
            new PurchaseMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        var renewed = await service.RenewAsync(
            purchased.Membership!.MembershipId,
            new RenewMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        Assert.True(renewed.Succeeded, $"{renewed.ErrorCode}: {renewed.Detail}");
        Assert.Equal("Scheduled", renewed.Membership!.Status);
        Assert.Equal(purchased.Membership.EndAt, renewed.Membership.StartAt);
        Assert.Equal(purchased.Membership.MembershipId, renewed.Membership.RenewedFromId);
        Assert.Equal(2, await provider.GetRequiredService<SportsCenterDbContext>().Payments.CountAsync());
        Assert.True((await service.CheckEntitlementAsync(member.MemberId, "GymAccess")).Allowed);
    }

    [Fact]
    public async Task RenewAnExpiredMembershipStartsNow()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "member-user");
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var expired = new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-OLD-1",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = Guid.NewGuid(),
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = DateTime.UtcNow.AddMonths(-2),
            EndAt = DateTime.UtcNow.AddMonths(-1),
            Status = "Expired",
            CreatedAt = DateTime.UtcNow.AddMonths(-2),
        };
        db.Memberships.Add(expired);
        await db.SaveChangesAsync();
        var before = DateTime.UtcNow;

        var renewed = await provider.GetRequiredService<IMembershipService>().RenewAsync(
            expired.MembershipId,
            new RenewMembershipRequest { PlanId = plan.PlanId, ReceivedByEmployeeId = ReceiverId },
            "manager-id",
            null);

        Assert.True(renewed.Succeeded, $"{renewed.ErrorCode}: {renewed.Detail}");
        Assert.Equal("Active", renewed.Membership!.Status);
        Assert.InRange(renewed.Membership.StartAt, before.AddSeconds(-2), DateTime.UtcNow.AddSeconds(2));
    }

    [Fact]
    public async Task ScheduledMembershipActivatesWhenTheCurrentTermExpires()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", null);
        var plan = await AddPlanAsync(provider, 100000m, 1, "Month", "GymAccess");
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var current = new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-CURRENT-1",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = Guid.NewGuid(),
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = DateTime.UtcNow.AddDays(-30),
            EndAt = DateTime.UtcNow.AddMinutes(-1),
            Status = "Active",
            CreatedAt = DateTime.UtcNow.AddDays(-30),
        };
        var next = new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-NEXT-1",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = Guid.NewGuid(),
            RenewedFromId = current.MembershipId,
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = plan.Price,
            BenefitsAtPurchaseJson = plan.BenefitsJson,
            StartAt = DateTime.UtcNow.AddMinutes(-1),
            EndAt = DateTime.UtcNow.AddDays(30),
            Status = "Scheduled",
            CreatedAt = DateTime.UtcNow.AddDays(-1),
        };
        db.Memberships.AddRange(current, next);
        await db.SaveChangesAsync();

        var expired = await provider.GetRequiredService<IMembershipService>().ExpireDueAsync(DateTime.UtcNow);

        Assert.Equal(1, expired);
        Assert.Equal("Expired", (await db.Memberships.AsNoTracking()
            .SingleAsync(item => item.MembershipNumber == "MBR-CURRENT-1")).Status);
        Assert.Equal("Active", (await db.Memberships.AsNoTracking()
            .SingleAsync(item => item.MembershipNumber == "MBR-NEXT-1")).Status);
    }

    private static async Task<Member> AddMemberAsync(
        ServiceProvider provider,
        string phoneNumber,
        string? userId,
        string status = "Active")
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var member = new Member
        {
            MemberId = Guid.NewGuid(),
            MemberNumber = $"MB-TEST-{phoneNumber}",
            UserId = userId,
            FullName = "Member Test",
            PhoneNumber = phoneNumber,
            Status = status,
            CreatedAt = DateTime.UtcNow,
        };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        return member;
    }

    private static async Task<Plan> AddPlanAsync(
        ServiceProvider provider,
        decimal price,
        int durationValue,
        string durationUnit,
        string benefitType,
        bool isActive = true)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var plan = new Plan
        {
            PlanId = Guid.NewGuid(),
            Code = $"PLAN-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            Name = "Monthly",
            Price = price,
            DurationValue = durationValue,
            DurationUnit = durationUnit,
            BenefitsJson = System.Text.Json.JsonSerializer.Serialize(
                new[] { new BenefitDefinition { Type = benefitType, IsUnlimited = true } },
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
        services.AddScoped<IPlanService, PlanService>();
        services.AddScoped<IMembershipService, MembershipService>();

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
