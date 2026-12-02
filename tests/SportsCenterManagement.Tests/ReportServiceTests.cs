using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Reports;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Reports;

namespace SportsCenterManagement.Tests;

public sealed class ReportServiceTests
{
    [Fact]
    public async Task RevenueUsesTheLocalDayAndCountsOnlySucceededPayments()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "Member One");
        var plan = await AddPlanAsync(provider);

        // 00:30 on 1 December local time, still 30 November in UTC.
        await AddPaymentAsync(provider, member, plan, 500000m, "Succeeded", new DateTime(2026, 11, 30, 17, 30, 0, DateTimeKind.Utc));
        // 23:30 on 30 November local time: outside the requested local day.
        await AddPaymentAsync(provider, member, plan, 100000m, "Succeeded", new DateTime(2026, 11, 30, 16, 30, 0, DateTimeKind.Utc));
        await AddPaymentAsync(provider, member, plan, 300000m, "Pending", null);

        var result = await provider.GetRequiredService<IReportService>().GetRevenueAsync(new RevenueReportQuery
        {
            From = new DateOnly(2026, 12, 1),
            To = new DateOnly(2026, 12, 1),
        });

        Assert.True(result.Succeeded, $"{result.ErrorCode}: {result.Detail}");
        Assert.Equal(500000m, result.Value!.CollectedAmount);
        Assert.Equal(1, result.Value.SucceededCount);
        Assert.Equal(300000m, result.Value.PendingAmount);
        Assert.Equal(1, result.Value.PendingCount);
        Assert.Equal(0m, result.Value.FailedAmount);
        // The order was created 00:30 local on the same date, so the sale belongs to 1 December too.
        Assert.Equal(500000m, result.Value.SalesAmount);
        Assert.Equal(1, result.Value.SalesCount);
        var day = Assert.Single(result.Value.Rows);
        Assert.Equal(new DateOnly(2026, 12, 1), day.Date);
        Assert.Equal(500000m, day.CollectedAmount);
    }

    [Fact]
    public async Task OccupancyAndAttendanceIgnoreCancelledSessions()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "Member One");
        var plan = await AddPlanAsync(provider);
        var sportClass = await AddClassAsync(provider);
        var start = new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc);

        var live = await AddSessionAsync(provider, sportClass, start, capacity: 10, "Completed");
        var cancelled = await AddSessionAsync(provider, sportClass, start.AddHours(4), capacity: 100, "Cancelled");

        var first = await AddBookingAsync(provider, live, member, "Confirmed");
        await AddBookingAsync(provider, live, member, "Confirmed");
        await AddBookingAsync(provider, cancelled, member, "Confirmed");
        await AddBookingAsync(provider, live, member, "Cancelled");

        await AddAttendanceAsync(provider, member, first.BookingId, "Present");
        var second = await provider.GetRequiredService<SportsCenterDbContext>().Bookings
            .AsNoTracking()
            .Where(item => item.SessionId == live.SessionId && item.Status == "Confirmed" && item.BookingId != first.BookingId)
            .FirstAsync();
        await AddAttendanceAsync(provider, member, second.BookingId, "Late");

        var result = await provider.GetRequiredService<IReportService>().GetClassesAsync(new ClassBookingReportQuery
        {
            From = new DateOnly(2026, 12, 1),
            To = new DateOnly(2026, 12, 1),
        });

        Assert.True(result.Succeeded, $"{result.ErrorCode}: {result.Detail}");
        Assert.Equal(2, result.Value!.TotalSessions);
        Assert.Equal(1, result.Value.CancelledSessions);
        Assert.Equal(10, result.Value.Capacity);
        Assert.Equal(2, result.Value.ConfirmedBookings);
        Assert.Equal(1, result.Value.CancelledBookings);
        Assert.Equal(1, result.Value.PresentCount);
        Assert.Equal(1, result.Value.LateCount);
        Assert.Equal(20m, result.Value.OccupancyRate);
        Assert.Equal(100m, result.Value.AttendanceRate);
    }

    [Fact]
    public async Task MembershipSalesUseThePurchaseSnapshot()
    {
        await using var provider = BuildProvider();
        var member = await AddMemberAsync(provider, "0901234567", "Member One");
        var plan = await AddPlanAsync(provider);
        var db = provider.GetRequiredService<SportsCenterDbContext>();

        plan.Price = 900000m;
        db.Memberships.Add(new Membership
        {
            MembershipId = Guid.NewGuid(),
            MembershipNumber = "MBR-REPORT-1",
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            PaymentId = Guid.NewGuid(),
            PlanNameAtPurchase = plan.Name,
            PriceAtPurchase = 500000m,
            BenefitsAtPurchaseJson = "[]",
            StartAt = new DateTime(2026, 12, 1, 2, 0, 0, DateTimeKind.Utc),
            EndAt = new DateTime(2027, 1, 1, 2, 0, 0, DateTimeKind.Utc),
            Status = "Active",
            CreatedAt = new DateTime(2026, 12, 1, 2, 0, 0, DateTimeKind.Utc),
        });
        await db.SaveChangesAsync();

        var result = await provider.GetRequiredService<IReportService>().GetMembershipsAsync(new ReportPeriodQuery
        {
            From = new DateOnly(2026, 12, 1),
            To = new DateOnly(2026, 12, 31),
        });

        Assert.True(result.Succeeded, $"{result.ErrorCode}: {result.Detail}");
        Assert.Equal(1, result.Value!.TotalSoldCount);
        Assert.Equal(500000m, result.Value.TotalSoldValue);
        var row = Assert.Single(result.Value.ByPlan);
        Assert.Equal(500000m, row.SoldValue);
        Assert.Equal(1, result.Value.ActiveCount);
    }

    [Fact]
    public async Task CoachReportIsScopedToTheSignedInCoach()
    {
        await using var provider = BuildProvider();
        var owner = await AddCoachAsync(provider, "coach-owner", "Owner Coach");
        var other = await AddCoachAsync(provider, "coach-other", "Other Coach");
        var service = provider.GetRequiredService<IReportService>();

        var own = await service.GetCoachesAsync(new CoachReportQuery(), "coach-owner", isCenterManager: false);
        var foreign = await service.GetCoachesAsync(
            new CoachReportQuery { CoachId = other.EmployeeId },
            "coach-owner",
            isCenterManager: false);
        var manager = await service.GetCoachesAsync(new CoachReportQuery(), "manager-user", isCenterManager: true);

        Assert.True(own.Succeeded, $"{own.ErrorCode}: {own.Detail}");
        Assert.Equal(owner.EmployeeId, own.Value!.ReportedCoachId);
        Assert.Equal(ReportErrorCodes.Forbidden, foreign.ErrorCode);
        Assert.True(manager.Succeeded, $"{manager.ErrorCode}: {manager.Detail}");
        Assert.Equal(2, manager.Value!.ActiveCoachCount);
    }

    [Fact]
    public async Task ReportRejectsAReversedPeriodAndAForeignPaymentStatus()
    {
        await using var provider = BuildProvider();
        var service = provider.GetRequiredService<IReportService>();

        var reversed = await service.GetMembersAsync(new ReportPeriodQuery
        {
            From = new DateOnly(2026, 12, 31),
            To = new DateOnly(2026, 12, 1),
        });
        var status = await service.GetRevenueAsync(new RevenueReportQuery { Status = "Unknown" });

        Assert.Equal(ReportErrorCodes.PeriodInvalid, reversed.ErrorCode);
        Assert.Equal(ReportErrorCodes.FilterInvalid, status.ErrorCode);
    }

    private static async Task<Employee> AddCoachAsync(ServiceProvider provider, string userId, string fullName)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var employee = new Employee
        {
            EmployeeId = Guid.NewGuid(),
            EmployeeNumber = $"EMP-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            UserId = userId,
            FullName = fullName,
            PhoneNumber = "0909999999",
            Email = $"{userId}@example.test",
            Position = "Coach",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Employees.Add(employee);

        var role = await db.Roles.FirstOrDefaultAsync(item => item.Name == "Coach");
        if (role is null)
        {
            role = new Microsoft.AspNetCore.Identity.IdentityRole("Coach") { Id = Guid.NewGuid().ToString() };
            db.Roles.Add(role);
            await db.SaveChangesAsync();
        }

        var user = await db.Users.FirstOrDefaultAsync(item => item.Id == userId);
        if (user is null)
        {
            user = new SportsCenterManagement.Infrastructure.Identity.ApplicationUser
            {
                Id = userId,
                UserName = userId,
                Email = $"{userId}@example.test",
                EmailConfirmed = true,
                AccountStatus = "Active",
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
        }

        db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<string>
        {
            UserId = user.Id,
            RoleId = role.Id,
        });
        await db.SaveChangesAsync();
        return employee;
    }

    private static async Task<Member> AddMemberAsync(ServiceProvider provider, string phone, string fullName)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var member = new Member
        {
            MemberId = Guid.NewGuid(),
            MemberNumber = $"MB-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            FullName = fullName,
            PhoneNumber = phone,
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Members.Add(member);
        await db.SaveChangesAsync();
        return member;
    }

    private static async Task<Plan> AddPlanAsync(ServiceProvider provider)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var plan = new Plan
        {
            PlanId = Guid.NewGuid(),
            Code = $"PLAN-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            Name = "Monthly",
            Price = 500000m,
            DurationValue = 1,
            DurationUnit = "Month",
            BenefitsJson = "[]",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        db.Plans.Add(plan);
        await db.SaveChangesAsync();
        return plan;
    }

    private static async Task<SportClass> AddClassAsync(ServiceProvider provider)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var sport = new Activity
        {
            ActivityId = Guid.NewGuid(),
            ActivityType = "Sport",
            Code = $"SPT-{Guid.NewGuid():N}"[..12].ToUpperInvariant(),
            Name = "Yoga",
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        var sportClass = new SportClass
        {
            ClassId = Guid.NewGuid(),
            ClassNumber = $"CLS-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            SportId = sport.ActivityId,
            ClassName = "Morning Yoga",
            MaxMembers = 10,
            DurationMinutes = 60,
            Status = "Published",
            CreatedAt = DateTime.UtcNow,
        };
        db.Activities.Add(sport);
        db.Classes.Add(sportClass);
        await db.SaveChangesAsync();
        return sportClass;
    }

    private static async Task<ClassSession> AddSessionAsync(
        ServiceProvider provider,
        SportClass sportClass,
        DateTime startAt,
        int capacity,
        string status)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var session = new ClassSession
        {
            SessionId = Guid.NewGuid(),
            ClassId = sportClass.ClassId,
            StartAt = startAt,
            EndAt = startAt.AddHours(1),
            Capacity = capacity,
            Status = status,
            CreatedAt = DateTime.UtcNow,
        };
        db.ClassSessions.Add(session);
        await db.SaveChangesAsync();
        return session;
    }

    private static async Task<Booking> AddBookingAsync(
        ServiceProvider provider,
        ClassSession session,
        Member member,
        string status)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var booking = new Booking
        {
            BookingId = Guid.NewGuid(),
            BookingNumber = $"BKG-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            SessionId = session.SessionId,
            MemberId = member.MemberId,
            MembershipId = Guid.NewGuid(),
            Status = status,
            BookedAt = DateTime.UtcNow.AddDays(-3),
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
    }

    private static async Task AddAttendanceAsync(
        ServiceProvider provider,
        Member member,
        Guid bookingId,
        string status)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        db.Attendances.Add(new Attendance
        {
            AttendanceId = Guid.NewGuid(),
            MemberId = member.MemberId,
            BookingId = bookingId,
            Status = status,
            RecordedBy = "coach-user",
            RecordedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private static async Task AddPaymentAsync(
        ServiceProvider provider,
        Member member,
        Plan plan,
        decimal amount,
        string status,
        DateTime? paidAt)
    {
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var now = paidAt ?? new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc);
        var order = new Order
        {
            OrderId = Guid.NewGuid(),
            OrderNumber = $"ORD-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            MemberId = member.MemberId,
            PlanId = plan.PlanId,
            OrderType = "Membership",
            Subtotal = amount,
            Status = status == "Succeeded" ? "Paid" : "PendingPayment",
            CreatedAt = now,
        };
        var payment = new Payment
        {
            PaymentId = Guid.NewGuid(),
            PaymentNumber = $"PAY-{Guid.NewGuid():N}"[..15].ToUpperInvariant(),
            OrderId = order.OrderId,
            MemberId = member.MemberId,
            Amount = amount,
            Method = "Cash",
            Status = status,
            PaidAt = paidAt,
            CreatedAt = now,
        };
        db.Orders.Add(order);
        db.Payments.Add(payment);
        await db.SaveChangesAsync();
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString("N")));
        services.AddScoped<IReportService, ReportService>();
        return services.BuildServiceProvider();
    }
}
