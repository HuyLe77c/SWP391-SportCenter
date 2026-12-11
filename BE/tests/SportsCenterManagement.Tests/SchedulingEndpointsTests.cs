using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Classes;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Contracts.Sessions;
using SportsCenterManagement.Application.Contracts.Sports;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class SchedulingEndpointsTests
{
    private const string ManagerEmail = "schedule-manager@example.test";
    private const string ReceptionistEmail = "schedule-receptionist@example.test";
    private const string CoachEmail = "schedule-coach@example.test";

    [Fact]
    public async Task ManagerCreatesSportClassAndSessionWithCoach()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 1);
        var sport = await CreateSportAsync(manager, "Yoga");
        var sportClass = await CreateClassAsync(manager, sport.SportId, "Yoga Beginner");
        var session = await CreateSessionAsync(manager, sportClass.ClassId, Slot(3, 10), coach.EmployeeId);

        Assert.Equal("Yoga", session.SportName);
        Assert.Equal("Yoga Beginner", session.ClassName);
        Assert.Equal("Open", session.Status);
        Assert.Equal(12, session.Capacity);
        Assert.Single(session.Coaches);
        Assert.Equal(coach.EmployeeId, session.Coaches.Single().CoachId);

        var listed = await manager.GetFromJsonAsync<SessionPageResponse>("/api/v1/class-sessions");

        Assert.NotNull(listed);
        Assert.Equal(1, listed.TotalCount);
        Assert.Equal(session.SessionId, listed.Items.Single().SessionId);
    }

    [Fact]
    public async Task OnlyManagersManageTheSchedule()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ReceptionistEmail, "Receptionist");
        await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var anonymous = factory.CreateClient();
        using var receptionist = await TestApiFactory.ClientForAsync(
            factory,
            ReceptionistEmail,
            TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var anonymousList = await anonymous.GetAsync("/api/v1/class-sessions");
        var receptionistSport = await receptionist.PostAsJsonAsync("/api/v1/sports", new { name = "Boxing" });
        var receptionistClass = await receptionist.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = Guid.NewGuid(),
            className = "Boxing Intro",
            defaultCapacity = 10,
            defaultDurationMinutes = 45,
        });
        var coachSession = await coach.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = Guid.NewGuid(),
            startAt = Slot(2, 9),
        });

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousList.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receptionistSport.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receptionistClass.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, coachSession.StatusCode);
    }

    [Fact]
    public async Task ClassRequiresAnActiveSportAndValidDefaults()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var sport = await CreateSportAsync(manager, "Pilates");
        var deactivated = await manager.PostAsync($"/api/v1/sports/{sport.SportId}/deactivate", null);
        var inactiveSport = await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport.SportId,
            className = "Pilates Core",
            defaultCapacity = 8,
            defaultDurationMinutes = 50,
        });
        var invalidDefaults = await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport.SportId,
            className = string.Empty,
            defaultCapacity = 0,
            defaultDurationMinutes = 0,
        });

        Assert.Equal(HttpStatusCode.NoContent, deactivated.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, inactiveSport.StatusCode);
        Assert.Equal("SPORT_INACTIVE", await CodeOfAsync(inactiveSport));
        Assert.Equal(HttpStatusCode.BadRequest, invalidDefaults.StatusCode);
    }

    [Fact]
    public async Task CoachCannotBeDoubleBooked()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 2);
        var sport = await CreateSportAsync(manager, "Strength");
        var sportClass = await CreateClassAsync(manager, sport.SportId, "Strength 101");

        var first = await CreateSessionAsync(manager, sportClass.ClassId, Slot(3, 18), coach.EmployeeId);
        var overlapping = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            startAt = Slot(3, 18).AddMinutes(30),
            coachId = coach.EmployeeId,
        });
        var adjacent = await CreateSessionAsync(manager, sportClass.ClassId, Slot(3, 19), coach.EmployeeId);

        Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);
        Assert.Equal(SessionErrorCodes.CoachTimeConflict, await CodeOfAsync(overlapping));
        Assert.Equal(Slot(3, 18).UtcDateTime, first.StartAt);
        Assert.Equal(Slot(3, 19).UtcDateTime, adjacent.StartAt);
    }

    [Fact]
    public async Task InactiveCoachCannotBeAssigned()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 3);
        var sport = await CreateSportAsync(manager, "Running");
        var sportClass = await CreateClassAsync(manager, sport.SportId, "Running Club");
        var session = await CreateSessionAsync(manager, sportClass.ClassId, Slot(4, 7));

        var terminated = await manager.PostAsJsonAsync(
            $"/api/v1/employees/{coach.EmployeeId}/terminate",
            new { status = "Inactive", reason = "Left the center" });
        var assigned = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/assign-coach",
            new { coachId = coach.EmployeeId });

        Assert.Equal(HttpStatusCode.OK, terminated.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, assigned.StatusCode);
        Assert.Equal(SessionErrorCodes.CoachNotAvailable, await CodeOfAsync(assigned));
    }

    [Fact]
    public async Task RescheduleRejectsCoachConflictAndKeepsChangeHistory()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 4);
        var sport = await CreateSportAsync(manager, "Spinning");
        var sportClass = await CreateClassAsync(manager, sport.SportId, "Spinning 45");

        await CreateSessionAsync(manager, sportClass.ClassId, Slot(5, 18), coach.EmployeeId);
        var second = await CreateSessionAsync(manager, sportClass.ClassId, Slot(5, 20), coach.EmployeeId);

        var conflicting = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{second.SessionId}/reschedule",
            new { startAt = Slot(5, 18).AddMinutes(15), reason = "Room clash" });
        var moved = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{second.SessionId}/reschedule",
            new { startAt = Slot(6, 18), reason = "Coach request" });
        var movedSession = await moved.Content.ReadFromJsonAsync<SessionResponse>();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var audited = await db.ChangeHistory.AnyAsync(record =>
            record.Action == "RescheduleClassSession"
            && record.RecordId == second.SessionId
            && record.Reason == "Coach request");

        Assert.Equal(HttpStatusCode.Conflict, conflicting.StatusCode);
        Assert.Equal(SessionErrorCodes.CoachTimeConflict, await CodeOfAsync(conflicting));
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(Slot(6, 18).UtcDateTime, movedSession!.StartAt);
        Assert.True(audited);
        Assert.Single(movedSession.Coaches);
    }

    [Fact]
    public async Task CapacityCannotDropBelowConfirmedBookings()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var sport = await CreateSportAsync(manager, "Zumba");
        var sportClass = await CreateClassAsync(manager, sport.SportId, "Zumba Party");
        var session = await CreateSessionAsync(manager, sportClass.ClassId, Slot(7, 19));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Bookings.Add(new Booking
            {
                BookingId = Guid.NewGuid(),
                BookingNumber = "BK-TEST-0001",
                SessionId = session.SessionId,
                MemberId = Guid.NewGuid(),
                MembershipId = Guid.NewGuid(),
                Status = "Confirmed",
                BookedAt = DateTime.UtcNow,
            });
            db.Bookings.Add(new Booking
            {
                BookingId = Guid.NewGuid(),
                BookingNumber = "BK-TEST-0002",
                SessionId = session.SessionId,
                MemberId = Guid.NewGuid(),
                MembershipId = Guid.NewGuid(),
                Status = "Confirmed",
                BookedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        var tooSmall = await manager.PatchAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}",
            new { capacity = 1 });
        var acceptable = await manager.PatchAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}",
            new { capacity = 5 });
        var updated = await acceptable.Content.ReadFromJsonAsync<SessionResponse>();

        Assert.Equal(HttpStatusCode.Conflict, tooSmall.StatusCode);
        Assert.Equal(SessionErrorCodes.HasBookings, await CodeOfAsync(tooSmall));
        Assert.Equal(HttpStatusCode.OK, acceptable.StatusCode);
        Assert.Equal(5, updated!.Capacity);
        Assert.Equal(2, updated.BookedCount);
    }

    [Fact]
    public async Task CoachReadsOnlyOwnSchedule()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var firstCoachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var secondCoachUser = await TestApiFactory.CreateUserAsync(factory, "schedule-coach-two@example.test", "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var firstCoach = await CreateCoachEmployeeAsync(manager, CoachEmail, firstCoachUser.Id, 5);
        var secondCoach = await CreateCoachEmployeeAsync(
            manager,
            "schedule-coach-two@example.test",
            secondCoachUser.Id,
            6);

        var sport = await CreateSportAsync(manager, "Boxing");
        var sportClass = await CreateClassAsync(manager, sport.SportId, "Boxing Basics");
        var ownSession = await CreateSessionAsync(manager, sportClass.ClassId, Slot(8, 17), firstCoach.EmployeeId);
        var foreignSession = await CreateSessionAsync(manager, sportClass.ClassId, Slot(8, 19), secondCoach.EmployeeId);

        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var listed = await coachClient.GetFromJsonAsync<SessionPageResponse>("/api/v1/class-sessions");
        var foreign = await coachClient.GetAsync($"/api/v1/class-sessions/{foreignSession.SessionId}");
        var own = await coachClient.GetAsync($"/api/v1/class-sessions/{ownSession.SessionId}");

        Assert.NotNull(listed);
        Assert.Equal(1, listed.TotalCount);
        Assert.Equal(ownSession.SessionId, listed.Items.Single().SessionId);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
    }

    [Fact]
    public async Task CancelKeepsAssignmentHistoryAndBlocksFurtherChanges()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 7);
        var sport = await CreateSportAsync(manager, "Mobility");
        var sportClass = await CreateClassAsync(manager, sport.SportId, "Mobility Flow");
        var session = await CreateSessionAsync(manager, sportClass.ClassId, Slot(9, 8), coach.EmployeeId);

        var cancelled = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/cancel",
            new { reason = "Coach unavailable" });
        var cancelledSession = await cancelled.Content.ReadFromJsonAsync<SessionResponse>();
        var reassign = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/assign-coach",
            new { coachId = coach.EmployeeId });

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var assignment = await db.ClassCoaches.FirstAsync(item => item.SessionId == session.SessionId);

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("Cancelled", cancelledSession!.Status);
        Assert.NotNull(assignment.EndedAt);
        Assert.Equal("Coach unavailable", assignment.EndReason);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, reassign.StatusCode);
        Assert.Equal(SessionErrorCodes.Cancelled, await CodeOfAsync(reassign));
    }

    private static async Task<SportResponse> CreateSportAsync(HttpClient manager, string name)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/sports", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SportResponse>())!;
    }

    private static async Task<ClassResponse> CreateClassAsync(HttpClient manager, Guid sportId, string className)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId,
            className,
            defaultCapacity = 12,
            defaultDurationMinutes = 60,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = (await response.Content.ReadFromJsonAsync<ClassResponse>())!;
        var published = await manager.PostAsync($"/api/v1/classes/{created.ClassId}/publish", null);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        return created;
    }

    private static async Task<SessionResponse> CreateSessionAsync(
        HttpClient manager,
        Guid classId,
        DateTimeOffset startAt,
        Guid? coachId = null)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId,
            startAt,
            coachId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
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

    private static async Task<string?> CodeOfAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    // Sessions now honour the centre's 06:00-22:00 Vietnam window even without a room.
    private static DateTimeOffset Slot(int daysFromNow, int hourLocal)
        => new(
            DateTime.UtcNow.AddHours(7).Date.AddDays(daysFromNow).AddHours(hourLocal - 7),
            TimeSpan.Zero);
}
