using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Attendance;
using SportsCenterManagement.Application.Contracts.Bookings;
using SportsCenterManagement.Application.Contracts.Classes;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Sessions;
using SportsCenterManagement.Application.Contracts.Sports;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class AttendanceEndpointsTests
{
    private const string ManagerEmail = "attendance-manager@example.test";
    private const string MemberEmail = "attendance-member@example.test";
    private const string CoachEmail = "attendance-coach@example.test";
    private const string OtherCoachEmail = "attendance-coach-two@example.test";

    [Fact]
    public async Task StaffRecordsAttendanceAndTheRosterShowsIt()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 31);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234581", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, coach.EmployeeId);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booking = await (await memberClient.PostAsJsonAsync("/api/v1/bookings", new { sessionId = session.SessionId }))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await StartSessionAsync(factory, session.SessionId);

        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var recorded = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new
            {
                entries = new[]
                {
                    new { bookingId = booking!.BookingId, status = "Present", notes = "On time" },
                },
            });
        var roster = await recorded.Content.ReadFromJsonAsync<SessionAttendanceResponse>();
        var readBack = await manager.GetFromJsonAsync<SessionAttendanceResponse>(
            $"/api/v1/class-sessions/{session.SessionId}/attendance");
        var coachRead = await coachClient.GetFromJsonAsync<SessionAttendanceResponse>(
            $"/api/v1/class-sessions/{session.SessionId}/attendance");

        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);
        Assert.NotNull(roster);
        Assert.Single(roster.Records);
        var record = roster.Records.Single();
        Assert.Equal("Present", record.Status);
        Assert.NotNull(record.AttendanceId);
        Assert.Equal("On time", record.Notes);
        Assert.NotNull(record.RecordedAt);
        Assert.False(roster.IsLocked);
        Assert.Equal("Yoga", roster.ClassName);
        Assert.Equal("Present", readBack!.Records.Single().Status);
        Assert.NotNull(coachRead);
        Assert.Equal("Present", coachRead.Records.Single().Status);
    }

    [Fact]
    public async Task MembersCannotReadOrRecordAttendance()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 32);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234582", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, coach.EmployeeId);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booking = await (await memberClient.PostAsJsonAsync("/api/v1/bookings", new { sessionId = session.SessionId }))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await StartSessionAsync(factory, session.SessionId);

        var read = await memberClient.GetAsync($"/api/v1/class-sessions/{session.SessionId}/attendance");
        var write = await memberClient.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = booking!.BookingId, status = "Present" } } });

        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Forbidden, await CodeOfAsync(write));
    }

    [Fact]
    public async Task CoachOfAnotherSessionCannotTouchAttendance()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var otherCoachUser = await TestApiFactory.CreateUserAsync(factory, OtherCoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 33);
        await CreateCoachEmployeeAsync(manager, OtherCoachEmail, otherCoachUser.Id, 34);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234583", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, coach.EmployeeId);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booking = await (await memberClient.PostAsJsonAsync("/api/v1/bookings", new { sessionId = session.SessionId }))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await StartSessionAsync(factory, session.SessionId);

        using var otherCoach = await TestApiFactory.ClientForAsync(factory, OtherCoachEmail, TestApiFactory.Password);
        var otherRead = await otherCoach.GetAsync($"/api/v1/class-sessions/{session.SessionId}/attendance");
        var otherWrite = await otherCoach.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = booking!.BookingId, status = "Present" } } });

        Assert.Equal(HttpStatusCode.Forbidden, otherRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, otherWrite.StatusCode);
    }

    [Fact]
    public async Task AttendanceRequiresABookingOfTheSession()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 35);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234584", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, coach.EmployeeId);
        await StartSessionAsync(factory, session.SessionId);

        var response = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = Guid.NewGuid(), status = "Present" } } });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(AttendanceErrorCodes.BookingNotFound, await CodeOfAsync(response));
    }

    [Fact]
    public async Task AttendanceCannotBeRecordedTwiceForTheSameBooking()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 36);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234585", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, coach.EmployeeId);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booking = await (await memberClient.PostAsJsonAsync("/api/v1/bookings", new { sessionId = session.SessionId }))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await StartSessionAsync(factory, session.SessionId);

        var first = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = booking!.BookingId, status = "Present" } } });
        var second = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = booking.BookingId, status = "Absent" } } });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Duplicate, await CodeOfAsync(second));
    }

    [Fact]
    public async Task AttendanceBeforeTheSessionStartsIsRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 37);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234586", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, coach.EmployeeId);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booking = await (await memberClient.PostAsJsonAsync("/api/v1/bookings", new { sessionId = session.SessionId }))
            .Content.ReadFromJsonAsync<BookingResponse>();

        var response = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = booking!.BookingId, status = "Present" } } });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(AttendanceErrorCodes.SessionClosed, await CodeOfAsync(response));
    }

    [Fact]
    public async Task InvalidStatusAndCheckOutAreRejectedBeforeWriting()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 38);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234587", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, coach.EmployeeId);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booking = await (await memberClient.PostAsJsonAsync("/api/v1/bookings", new { sessionId = session.SessionId }))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await StartSessionAsync(factory, session.SessionId);

        var badStatus = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = booking!.BookingId, status = "Holiday" } } });
        var badCheckOut = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new
            {
                entries = new[]
                {
                    new
                    {
                        bookingId = booking.BookingId,
                        status = "Present",
                        checkInAt = DateTimeOffset.UtcNow,
                        checkOutAt = DateTimeOffset.UtcNow.AddMinutes(-30),
                    },
                },
            });

        Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);
        Assert.Equal(AttendanceErrorCodes.ValidationError, await CodeOfAsync(badStatus));
        Assert.Equal(HttpStatusCode.BadRequest, badCheckOut.StatusCode);
        Assert.Equal(AttendanceErrorCodes.ValidationError, await CodeOfAsync(badCheckOut));
    }

    private static async Task StartSessionAsync(
        WebApplicationFactory<Program> factory,
        Guid sessionId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var session = await db.ClassSessions.FirstAsync(item => item.SessionId == sessionId);
        session.StartAt = DateTime.UtcNow.AddHours(-1);
        session.EndAt = session.StartAt.AddHours(1);
        await db.SaveChangesAsync();
    }

    private static async Task<SessionResponse> CreateBookableSessionAsync(
        HttpClient manager,
        Guid coachId)
    {
        var sportResponse = await manager.PostAsJsonAsync("/api/v1/sports", new { name = "Yoga" + Guid.NewGuid().ToString("N")[..6] });
        Assert.Equal(HttpStatusCode.Created, sportResponse.StatusCode);
        var sport = (await sportResponse.Content.ReadFromJsonAsync<SportResponse>())!;

        var classResponse = await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport.SportId,
            className = "Yoga",
            defaultCapacity = 10,
            defaultDurationMinutes = 60,
        });
        Assert.Equal(HttpStatusCode.Created, classResponse.StatusCode);
        var created = (await classResponse.Content.ReadFromJsonAsync<ClassResponse>())!;
        var published = await manager.PostAsync($"/api/v1/classes/{created.ClassId}/publish", null);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);

        var sessionResponse = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = created.ClassId,
            startAt = DateTimeOffset.UtcNow.Date.AddDays(3).AddHours(10),
            coachId,
        });
        Assert.Equal(HttpStatusCode.Created, sessionResponse.StatusCode);
        return (await sessionResponse.Content.ReadFromJsonAsync<SessionResponse>())!;
    }

    private static async Task<Guid> CreateMembershipAsync(
        WebApplicationFactory<Program> factory,
        HttpClient manager,
        string managerUserId,
        string phone,
        string memberUserId)
    {
        var planResponse = await manager.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Plan " + phone,
            price = 500000,
            durationValue = 1,
            durationUnit = "Month",
            benefits = new[] { new { type = "GroupClass", isUnlimited = true } },
        });
        Assert.True(planResponse.IsSuccessStatusCode, await planResponse.Content.ReadAsStringAsync());
        var plan = await planResponse.Content.ReadFromJsonAsync<PlanResponse>();

        var memberResponse = await manager.PostAsJsonAsync("/api/v1/members", new
        {
            fullName = "Member " + phone,
            phoneNumber = phone,
            userId = memberUserId,
        });
        Assert.Equal(HttpStatusCode.Created, memberResponse.StatusCode);
        var member = (await memberResponse.Content.ReadFromJsonAsync<MemberResponse>())!;

        var cashierId = await AddCashierAsync(factory, managerUserId);
        var purchase = await manager.PostAsJsonAsync(
            $"/api/v1/members/{member.MemberId}/memberships",
            new { planId = plan!.PlanId, receivedByEmployeeId = cashierId });
        Assert.True(purchase.IsSuccessStatusCode, await purchase.Content.ReadAsStringAsync());

        var membership = await purchase.Content.ReadFromJsonAsync<MembershipResponse>();
        Assert.NotNull(membership);
        return membership.MembershipId;
    }

    private static async Task<EmployeeResponse> CreateCoachEmployeeAsync(
        HttpClient manager,
        string email,
        string userId,
        int phoneSeed)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/employees", new
        {
            fullName = "Coach " + email.Split('@')[0],
            phoneNumber = $"09{phoneSeed:D8}",
            email,
            position = "Coach",
            role = "Coach",
            userId,
            coachProfile = new { specialization = "Group class", yearsOfExperience = 3, isPublic = true },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeResponse>())!;
    }

    private static async Task<Guid> AddCashierAsync(
        WebApplicationFactory<Program> factory,
        string managerUserId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var existing = db.Employees.FirstOrDefault(item => item.UserId == managerUserId);
        if (existing is not null)
        {
            return existing.EmployeeId;
        }

        var employee = new Employee
        {
            EmployeeId = Guid.NewGuid(),
            EmployeeNumber = $"EMP-CASH-{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            UserId = managerUserId,
            FullName = "Cashier",
            PhoneNumber = "0900000000",
            Email = "cashier@example.test",
            Position = "Receptionist",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        return employee.EmployeeId;
    }

    private static async Task<string?> CodeOfAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
