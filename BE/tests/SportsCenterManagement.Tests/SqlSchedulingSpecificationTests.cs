using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SportsCenterManagement.Application.Contracts.Bookings;
using SportsCenterManagement.Application.Contracts.Attendance;
using SportsCenterManagement.Application.Contracts.PT;
using SportsCenterManagement.Application.Contracts.Sessions;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Bookings;
using SportsCenterManagement.Infrastructure.Attendances;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.PT;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Tests;

public sealed partial class SqlServerSpecificationTests
{
    [Fact]
    public async Task TwoMembersCannotBookTheSameCoachSlotConcurrentlyOnSql()
    {
        var data = await SeedSchedulingAsync(5);
        var second = await SecondSchedulingMemberAsync(data);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Book(string user, Guid membership)
        {
            await using var db = Context(); await gate.Task;
            return (await Pt(db).CreateAsync(new CreatePTSessionRequest { CoachId = data.Coach,
                StartAt = new DateTimeOffset(data.Start), DurationMinutes = 60, MembershipId = membership }, new PtSessionActor(user, false), null)).Succeeded;
        }
        var tasks = new[] { Book(data.UserId, data.Membership), Book(second.UserId, second.Membership) };
        gate.SetResult(); var outcomes = await Task.WhenAll(tasks);
        Assert.Single(outcomes, x => x);
        await using var verify = Context();
        Assert.Equal(1, await verify.PTSessions.CountAsync(x => x.CoachId == data.Coach && x.StartAt == data.Start && x.Status == "Confirmed"));
    }

    [Fact]
    public async Task CoachClassAssignmentAndPtBookingShareOneSqlCalendar()
    {
        var data = await SeedSchedulingAsync(5);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Assign()
        {
            await using var db = Context(); await gate.Task;
            var service = new ClassSessionService(db, new AuditWriter(db, NullLogger<AuditWriter>.Instance), new NotificationPublisher(db, NullLogger<NotificationPublisher>.Instance));
            return (await service.AssignCoachAsync(data.Sessions[0], new AssignCoachRequest { CoachId = data.Coach }, data.UserId, null)).Succeeded;
        }
        async Task<bool> Book()
        {
            await using var db = Context(); await gate.Task;
            return (await Pt(db).CreateAsync(new CreatePTSessionRequest { CoachId = data.Coach, StartAt = new DateTimeOffset(data.Start), DurationMinutes = 60,
                MembershipId = data.Membership }, new PtSessionActor(data.UserId, false), null)).Succeeded;
        }
        var tasks = new[] { Assign(), Book() }; gate.SetResult();
        Assert.Single(await Task.WhenAll(tasks), x => x);
        await using var verify = Context();
        var assignments = await verify.ClassCoaches.CountAsync(x => x.CoachId == data.Coach && x.EndedAt == null);
        var pt = await verify.PTSessions.CountAsync(x => x.CoachId == data.Coach && x.Status == "Confirmed");
        Assert.Equal(1, assignments + pt);
    }

    [Fact]
    public async Task InvalidAttendanceBatchRollsBackAndConcurrentRetryWritesOneMarkOnSql()
    {
        var data = await SeedSchedulingAsync(5); var bookingId = Guid.NewGuid();
        await using (var db = Context())
        {
            var session = await db.ClassSessions.SingleAsync(x => x.SessionId == data.Sessions[0]);
            session.StartAt = DateTime.UtcNow.AddHours(-2); session.EndAt = DateTime.UtcNow.AddHours(-1);
            db.Bookings.Add(new Booking { BookingId = bookingId, BookingNumber = "SQL-ATT-BK", MemberId = data.Member,
                MembershipId = data.Membership, SessionId = session.SessionId, Status = "Confirmed" });
            await db.SaveChangesAsync();
        }
        var actor = new AttendanceActor(data.UserId, true, false);
        static AttendanceService Attendance(SportsCenterDbContext db) => new(db, new AuditWriter(db, NullLogger<AuditWriter>.Instance));
        await using (var db = Context())
        {
            var rejected = await Attendance(db).RecordAsync(data.Sessions[0], new RecordAttendanceRequest { Entries = [
                new AttendanceEntryRequest { BookingId = bookingId, Status = "Present" },
                new AttendanceEntryRequest { BookingId = Guid.NewGuid(), Status = "Present" }] }, actor, null);
            Assert.False(rejected.Succeeded);
        }
        await using (var verify = Context()) Assert.Empty(await verify.Attendances.ToListAsync());
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Record()
        {
            await using var db = Context(); await gate.Task;
            return (await Attendance(db).RecordAsync(data.Sessions[0], new RecordAttendanceRequest {
                Entries = [new AttendanceEntryRequest { BookingId = bookingId, Status = "Present" }] }, actor, null)).Succeeded;
        }
        var tasks = new[] { Record(), Record() }; gate.SetResult();
        Assert.Single(await Task.WhenAll(tasks), x => x);
        await using var final = Context();
        Assert.Single(await final.Attendances.Where(x => x.BookingId == bookingId).ToListAsync());
    }

    // §11.3/§17.3 cross-module member calendar invariant; deterministic sequential repro.
    [Fact]
    public async Task ClassBookingRejectsAnExistingOverlappingPtSessionOnSql()
    {
        var data = await SeedSchedulingAsync(5);
        await using (var db = Context())
        {
            db.PTSessions.Add(new PTSession { PTSessionId = Guid.NewGuid(), PTNumber = "SQL-PT-EXISTING", MemberId = data.Member,
                MembershipId = data.Membership, CoachId = data.Coach, StartAt = data.Start, EndAt = data.Start.AddHours(1), Status = "Confirmed" });
            await db.SaveChangesAsync();
        }
        await using var act = Context();
        var result = await Bookings(act).CreateAsync(new CreateBookingRequest { SessionId = data.Sessions[0], MembershipId = data.Membership }, new BookingActor(data.UserId, false), null);
        Assert.False(result.Succeeded);
        Assert.Equal(BookingErrorCodes.TimeConflict, result.ErrorCode);
        await using var verify = Context();
        Assert.Empty(await verify.Bookings.Where(x => x.MemberId == data.Member).ToListAsync());
    }

    // §17.8/§22.7: same member, different sessions, one remaining class credit.
    [Fact]
    public async Task ConcurrentClassBookingsCannotSpendTheSameLastCreditOnSql()
    {
        var data = await SeedSchedulingAsync(1);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Book(Guid session)
        {
            await using var db = Context();
            await gate.Task;
            return (await Bookings(db).CreateAsync(new CreateBookingRequest { SessionId = session, MembershipId = data.Membership }, new BookingActor(data.UserId, false), null)).Succeeded;
        }
        var pending = data.Sessions.Select(Book).ToArray();
        gate.SetResult();
        var outcomes = await Task.WhenAll(pending);
        Assert.Single(outcomes, x => x);
        await using var verify = Context();
        Assert.Equal(1, await verify.Bookings.CountAsync(x => x.MembershipId == data.Membership && x.Status == "Confirmed"));
    }

    // §11.3 credit: nonoverlapping slots for different coaches still share the same allowance.
    [Fact]
    public async Task ConcurrentPtBookingsCannotSpendTheSameLastCreditOnSql()
    {
        var data = await SeedSchedulingAsync(1);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<bool> Book(int index)
        {
            await using var db = Context();
            await gate.Task;
            return (await Pt(db).CreateAsync(new CreatePTSessionRequest { CoachId = index == 0 ? data.Coach : data.OtherCoach,
                StartAt = new DateTimeOffset(data.Start.AddDays(index)), DurationMinutes = 60, MembershipId = data.Membership }, new PtSessionActor(data.UserId, false), null)).Succeeded;
        }
        var pending = new[] { Book(0), Book(1) };
        gate.SetResult();
        var outcomes = await Task.WhenAll(pending);
        Assert.Single(outcomes, x => x);
        await using var verify = Context();
        Assert.Equal(1, await verify.PTSessions.CountAsync(x => x.MembershipId == data.Membership && x.Status == "Confirmed"));
    }

    private static BookingService Bookings(SportsCenterDbContext db) => new(db, new AuditWriter(db, NullLogger<AuditWriter>.Instance), new NotificationPublisher(db, NullLogger<NotificationPublisher>.Instance));
    private static PtSessionService Pt(SportsCenterDbContext db) => new(db, new AuditWriter(db, NullLogger<AuditWriter>.Instance), new NotificationPublisher(db, NullLogger<NotificationPublisher>.Instance));

    private async Task<SchedulingData> SeedSchedulingAsync(int credits)
    {
        await using var db = Context();
        var userId = Guid.NewGuid().ToString();
        var coachUser = Guid.NewGuid().ToString();
        var otherCoachUser = Guid.NewGuid().ToString();
        db.Users.AddRange(new ApplicationUser { Id = userId, UserName = "sql-member" }, new ApplicationUser { Id = coachUser, UserName = "sql-coach" }, new ApplicationUser { Id = otherCoachUser, UserName = "sql-other-coach" });
        var role = await db.Roles.SingleAsync(x => x.Name == "Coach");
        db.UserRoles.AddRange(new IdentityUserRole<string> { UserId = coachUser, RoleId = role.Id }, new IdentityUserRole<string> { UserId = otherCoachUser, RoleId = role.Id });
        var member = Guid.NewGuid(); var coach = Guid.NewGuid(); var otherCoach = Guid.NewGuid(); var membership = Guid.NewGuid();
        db.Members.Add(Member(member, userId, "Scheduling synthetic member", "0900000081"));
        db.Employees.AddRange(new Employee { EmployeeId = coach, UserId = coachUser, EmployeeNumber = "SQL-COACH-A", FullName = "Synthetic coach A", PhoneNumber = "0900000082", Email = "coach.a@example.test", Position = "Coach", Status = "Active" },
            new Employee { EmployeeId = otherCoach, UserId = otherCoachUser, EmployeeNumber = "SQL-COACH-B", FullName = "Synthetic coach B", PhoneNumber = "0900000083", Email = "coach.b@example.test", Position = "Coach", Status = "Active" });
        var sport = Guid.NewGuid(); var classId = Guid.NewGuid(); var plan = Guid.NewGuid(); var order = Guid.NewGuid(); var payment = Guid.NewGuid();
        db.Activities.Add(new Activity { ActivityId = sport, ActivityType = "Sport", Code = "SQL-SCH-SP", Name = "Scheduling sport", IsActive = true });
        db.Classes.Add(new SportClass { ClassId = classId, SportId = sport, ClassNumber = "SQL-SCH-CL", ClassName = "Scheduling class", MaxMembers = 10, DurationMinutes = 60, Status = "Published" });
        db.Plans.Add(new Plan { PlanId = plan, Code = "SQL-SCH-PL", Name = "Scheduling plan", Price = 100, DurationValue = 1, DurationUnit = "Month", BenefitsJson = "[]" });
        db.Orders.Add(new Order { OrderId = order, OrderNumber = "SQL-SCH-OR", MemberId = member, PlanId = plan, OrderType = "Membership", Subtotal = 100 });
        db.Payments.Add(new Payment { PaymentId = payment, PaymentNumber = "SQL-SCH-PAY", OrderId = order, MemberId = member, Amount = 100 });
        db.Memberships.Add(new Membership { MembershipId = membership, MembershipNumber = "SQL-SCH-MB", MemberId = member, PlanId = plan, PaymentId = payment,
            PlanNameAtPurchase = "Scheduling plan", PriceAtPurchase = 100, StartAt = DateTime.UtcNow.AddDays(-1), EndAt = DateTime.UtcNow.AddMonths(1), Status = "Active",
            BenefitsAtPurchaseJson = $"[{{\"type\":\"GroupClass\",\"value\":{credits}}},{{\"type\":\"PersonalTraining\",\"value\":{credits}}}]" });
        var start = DateTime.SpecifyKind(DateTime.UtcNow.Date.AddDays(3).AddHours(2), DateTimeKind.Utc); // 09:00 UTC+7
        var sessions = new[] { Guid.NewGuid(), Guid.NewGuid() };
        for (var i = 0; i < sessions.Length; i++) db.ClassSessions.Add(new ClassSession { SessionId = sessions[i], ClassId = classId, Capacity = 10, Status = "Open", StartAt = start.AddDays(i), EndAt = start.AddDays(i).AddHours(1) });
        await db.SaveChangesAsync();
        return new SchedulingData(member, membership, coach, otherCoach, userId, start, sessions);
    }
    private sealed record SchedulingData(Guid Member, Guid Membership, Guid Coach, Guid OtherCoach, string UserId, DateTime Start, Guid[] Sessions);

    private async Task<SchedulingData> SecondSchedulingMemberAsync(SchedulingData original)
    {
        await using var db = Context(); var user = Guid.NewGuid().ToString(); var member = Guid.NewGuid();
        db.Users.Add(new ApplicationUser { Id = user, UserName = "sql-second-member" });
        db.Members.Add(Member(member, user, "Second synthetic member", "0900000084"));
        var first = await db.Memberships.SingleAsync(x => x.MembershipId == original.Membership);
        var order = Guid.NewGuid(); var payment = Guid.NewGuid(); var membership = Guid.NewGuid();
        db.Orders.Add(new Order { OrderId = order, OrderNumber = "SQL-SCH-OR2", MemberId = member, PlanId = first.PlanId, OrderType = "Membership", Subtotal = 100 });
        db.Payments.Add(new Payment { PaymentId = payment, PaymentNumber = "SQL-SCH-PAY2", OrderId = order, MemberId = member, Amount = 100 });
        db.Memberships.Add(new Membership { MembershipId = membership, MembershipNumber = "SQL-SCH-MB2", MemberId = member, PlanId = first.PlanId, PaymentId = payment,
            PlanNameAtPurchase = first.PlanNameAtPurchase, PriceAtPurchase = 100, StartAt = first.StartAt, EndAt = first.EndAt, Status = "Active", BenefitsAtPurchaseJson = first.BenefitsAtPurchaseJson });
        await db.SaveChangesAsync();
        return original with { Member = member, Membership = membership, UserId = user };
    }
}
