using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.CheckIns;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public class CheckInEntitlementTests
{
    protected virtual WebApplicationFactory<Program> CreateFactory() => TestApiFactory.Create();

    [Theory]
    [InlineData("Suspended", "MEMBERSHIP_SUSPENDED")]
    [InlineData("Cancelled", "MEMBERSHIP_CANCELLED")]
    [InlineData("Expired", "MEMBERSHIP_EXPIRED")]
    [InlineData("Scheduled", "MEMBERSHIP_EXPIRED")]
    [InlineData("PastEnd", "MEMBERSHIP_EXPIRED")]
    [InlineData("FutureStart", "MEMBERSHIP_EXPIRED")]
    [InlineData("BlockedMember", "CHECKIN_MEMBER_BLOCKED")]
    [InlineData("NoBenefit", "CHECKIN_BENEFIT_INVALID")]
    [InlineData("WrongSport", "CHECKIN_BENEFIT_INVALID")]
    [InlineData("OverlappingSport", "CHECKIN_BENEFIT_INVALID")]
    [InlineData("ZeroAllowance", "CHECKIN_INSUFFICIENT_CREDIT")]
    [InlineData("WrongOwner", "MEMBERSHIP_NOT_FOUND")]
    public async Task RechecksEntitlementBeforeCreatingAttendance(string change, string code)
    {
        using var factory = CreateFactory();
        var actor = await TestApiFactory.CreateUserAsync(factory, "desk@example.test", "Receptionist");
        var bookingId = await SeedAsync(factory, actor.Id);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var membership = await db.Memberships.SingleAsync();
            switch (change)
            {
                case "PastEnd": membership.EndAt = DateTime.UtcNow.AddMinutes(-1); break;
                case "FutureStart": membership.StartAt = DateTime.UtcNow.AddHours(1); break;
                case "BlockedMember": (await db.Members.SingleAsync()).Status = "Blocked"; break;
                case "NoBenefit": membership.BenefitsAtPurchaseJson = "[]"; break;
                case "WrongSport": membership.BenefitsAtPurchaseJson = "[{\"type\":\"GroupClass\",\"isUnlimited\":true},{\"type\":\"SportAccess\",\"description\":\"SWIMMING\"}]"; break;
                case "OverlappingSport": membership.BenefitsAtPurchaseJson = "[{\"type\":\"GroupClass\",\"isUnlimited\":true},{\"type\":\"SportAccess\",\"description\":\"AERIAL_YOGA\"}]"; break;
                case "ZeroAllowance": membership.BenefitsAtPurchaseJson = "[{\"type\":\"GroupClass\",\"value\":0,\"isUnlimited\":false}]"; break;
                case "WrongOwner":
                    var other = new Member { MemberId = Guid.NewGuid(), MemberNumber = "OTHER", FullName = "Other member", PhoneNumber = "0905556666", Status = "Active" };
                    db.Members.Add(other);
                    membership.MemberId = other.MemberId;
                    break;
                default: membership.Status = change; break;
            }
            await db.SaveChangesAsync();
        }
        using var desk = await TestApiFactory.ClientForAsync(factory, "desk@example.test", TestApiFactory.Password);
        var response = await desk.PostAsJsonAsync("/api/v1/check-ins", new { bookingId });
        Assert.Equal(change == "BlockedMember" ? HttpStatusCode.Forbidden : HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains(code, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var verification = factory.Services.CreateScope();
        var actual = verification.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Empty(await actual.Attendances.ToListAsync());
        Assert.False(await actual.ChangeHistory.AnyAsync(x => x.Action == "CheckInMember"));
    }

    [Fact]
    public async Task LastReservedClassCanCheckInAndRetryWithoutConsumingAnotherCredit()
    {
        using var factory = CreateFactory();
        var actor = await TestApiFactory.CreateUserAsync(factory, "desk@example.test", "Receptionist");
        var id = await SeedAsync(factory, actor.Id);
        using var desk = await TestApiFactory.ClientForAsync(factory, "desk@example.test", TestApiFactory.Password);
        var first = await desk.PostAsJsonAsync("/api/v1/check-ins", new { bookingNumber = "BOOK-CHECKIN" });
        var second = await desk.PostAsJsonAsync("/api/v1/check-ins", new { bookingId = id });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var firstBody = (await first.Content.ReadFromJsonAsync<CheckInResponse>())!;
        var secondBody = (await second.Content.ReadFromJsonAsync<CheckInResponse>())!;
        Assert.Equal(firstBody.AttendanceId, secondBody.AttendanceId);
        Assert.Equal(firstBody.CheckInAt, secondBody.CheckInAt);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Single(await db.Attendances.ToListAsync());
        Assert.Empty(await db.CreditHistory.ToListAsync());
        Assert.Equal("Confirmed", (await db.Bookings.SingleAsync()).Status);
    }

    [Fact]
    public async Task AnotherActivePackageDoesNotBypassCancelledBookedPackageOrModifyExistingAttendance()
    {
        using var factory = CreateFactory();
        var actor = await TestApiFactory.CreateUserAsync(factory, "desk@example.test", "Receptionist");
        var id = await SeedAsync(factory, actor.Id);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var original = await db.Memberships.SingleAsync();
            original.Status = "Cancelled";
            await db.SaveChangesAsync();
            var replacementOrder = new Order { OrderId = Guid.NewGuid(), OrderNumber = "ORD-ALTERNATE", MemberId = original.MemberId, PlanId = original.PlanId, OrderType = "Membership", Status = "Paid" };
            var replacementPayment = new Payment { PaymentId = Guid.NewGuid(), PaymentNumber = "PAY-ALTERNATE", OrderId = replacementOrder.OrderId, MemberId = original.MemberId, Status = "Succeeded", PaidAt = DateTime.UtcNow, ReceivedBy = (await db.Employees.SingleAsync()).EmployeeId };
            db.AddRange(replacementOrder, replacementPayment);
            db.Memberships.Add(new Membership { MembershipId = Guid.NewGuid(), MembershipNumber = "ALTERNATE", MemberId = original.MemberId, PlanId = original.PlanId, PaymentId = replacementPayment.PaymentId, PlanNameAtPurchase = original.PlanNameAtPurchase, BenefitsAtPurchaseJson = original.BenefitsAtPurchaseJson, StartAt = original.StartAt, EndAt = original.EndAt, Status = "Active" });
            db.Attendances.Add(new Attendance { AttendanceId = Guid.NewGuid(), MemberId = original.MemberId, BookingId = id, Status = "Absent", RecordedBy = actor.Id, RecordedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }
        using var desk = await TestApiFactory.ClientForAsync(factory, "desk@example.test", TestApiFactory.Password);
        var response = await desk.PostAsJsonAsync("/api/v1/check-ins", new { bookingId = id });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("MEMBERSHIP_CANCELLED", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        using var check = factory.Services.CreateScope();
        var attendance = await check.ServiceProvider.GetRequiredService<SportsCenterDbContext>().Attendances.SingleAsync();
        Assert.Equal("Absent", attendance.Status);
        Assert.Null(attendance.CheckInAt);
    }

    protected static async Task<Guid> SeedAsync(WebApplicationFactory<Program> factory, string actorId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var member = new Member { MemberId = Guid.NewGuid(), MemberNumber = "MEM-CHECKIN", FullName = "Check-in member", PhoneNumber = "0902223333", Status = "Active" };
        var employee = new Employee { EmployeeId = Guid.NewGuid(), EmployeeNumber = "EMP-CHECKIN", UserId = actorId, FullName = "Desk employee", PhoneNumber = "0903334444", Email = "desk@example.test", Position = "Receptionist", Status = "Active" };
        var plan = new Plan { PlanId = Guid.NewGuid(), Code = "PLAN-CHECKIN", Name = "One class", DurationValue = 1, DurationUnit = "Month", BenefitsJson = "[{\"type\":\"GroupClass\",\"value\":1,\"isUnlimited\":false}]" };
        var order = new Order { OrderId = Guid.NewGuid(), OrderNumber = "ORD-CHECKIN", MemberId = member.MemberId, PlanId = plan.PlanId, OrderType = "Membership", Status = "Paid" };
        var payment = new Payment { PaymentId = Guid.NewGuid(), PaymentNumber = "PAY-CHECKIN", OrderId = order.OrderId, MemberId = member.MemberId, Status = "Succeeded", PaidAt = DateTime.UtcNow, ReceivedBy = employee.EmployeeId };
        var membership = new Membership { MembershipId = Guid.NewGuid(), MembershipNumber = "MS-CHECKIN", MemberId = member.MemberId, PlanId = plan.PlanId, PaymentId = payment.PaymentId, PlanNameAtPurchase = plan.Name, BenefitsAtPurchaseJson = plan.BenefitsJson, StartAt = DateTime.UtcNow.AddDays(-10), EndAt = DateTime.UtcNow.AddDays(10), Status = "Active" };
        var sport = new Activity { ActivityId = Guid.NewGuid(), ActivityType = "Sport", Code = "YOGA", Name = "Yoga" };
        var sportClass = new SportClass { ClassId = Guid.NewGuid(), ClassNumber = "CLASS-CHECKIN", SportId = sport.ActivityId, ClassName = "Yoga", MaxMembers = 10, DurationMinutes = 60, Status = "Published" };
        var session = new ClassSession { SessionId = Guid.NewGuid(), ClassId = sportClass.ClassId, StartAt = DateTime.UtcNow.AddMinutes(-10), EndAt = DateTime.UtcNow.AddMinutes(50), Capacity = 10, Status = "Open" };
        var booking = new Booking { BookingId = Guid.NewGuid(), BookingNumber = "BOOK-CHECKIN", MemberId = member.MemberId, MembershipId = membership.MembershipId, SessionId = session.SessionId, Status = "Confirmed", BookedAt = DateTime.UtcNow.AddDays(-1) };
        db.AddRange(member, employee, plan, order, payment, membership, sport, sportClass, session, booking);
        await db.SaveChangesAsync();
        return booking.BookingId;
    }
}
