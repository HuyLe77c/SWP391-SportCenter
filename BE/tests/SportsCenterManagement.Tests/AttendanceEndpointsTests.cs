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
using SportsCenterManagement.Application.Contracts.PT;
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

    [Fact]
    public async Task UpdateChangesTheStatusAndWritesBeforeAndAfterToTheAuditLog()
    {
        using var marked = await CreateMarkedSessionAsync(41);

        var response = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new
            {
                status = "Late",
                notes = "Arrived after the warm-up",
                reason = "Member checked in late",
            });
        var updated = await response.Content.ReadFromJsonAsync<AttendanceResponse>();
        var roster = await marked.Manager.GetFromJsonAsync<SessionAttendanceResponse>(
            $"/api/v1/class-sessions/{marked.Session.SessionId}/attendance");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(updated);
        Assert.Equal(marked.AttendanceId, updated.AttendanceId);
        Assert.Equal(marked.Booking.BookingId, updated.BookingId);
        Assert.Equal("Late", updated.Status);
        Assert.Equal("Arrived after the warm-up", updated.Notes);
        Assert.NotEqual(default, updated.RecordedAt);
        Assert.Equal("Late", roster!.Records.Single().Status);
        Assert.Equal("Arrived after the warm-up", roster.Records.Single().Notes);

        using var scope = marked.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var audit = await db.ChangeHistory.SingleAsync(
            item => item.Action == "UpdateAttendance" && item.RecordId == marked.AttendanceId);

        Assert.Equal("Member checked in late", audit.Reason);
        Assert.Equal("Attendance", audit.RecordType);
        Assert.Contains("\"Status\":\"Present\"", audit.BeforeJson);
        Assert.Contains("\"Status\":\"Late\"", audit.AfterJson);
    }

    [Fact]
    public async Task UpdateRequiresAReasonAndKeepsTheRecordWhenItIsMissing()
    {
        using var marked = await CreateMarkedSessionAsync(42);

        var response = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "   " });
        var roster = await marked.Manager.GetFromJsonAsync<SessionAttendanceResponse>(
            $"/api/v1/class-sessions/{marked.Session.SessionId}/attendance");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AttendanceErrorCodes.ValidationError, await CodeOfAsync(response));
        Assert.Equal("Present", roster!.Records.Single().Status);
    }

    [Fact]
    public async Task LockedAttendanceCannotBeEdited()
    {
        using var marked = await CreateMarkedSessionAsync(43);

        await WithDbAsync(marked.Factory, async db =>
        {
            var session = await db.ClassSessions.FirstAsync(item => item.SessionId == marked.Session.SessionId);
            session.AttendanceLockedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        });

        var sessionLocked = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "Correcting the mark" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, sessionLocked.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Locked, await CodeOfAsync(sessionLocked));

        await WithDbAsync(marked.Factory, async db =>
        {
            var session = await db.ClassSessions.FirstAsync(item => item.SessionId == marked.Session.SessionId);
            session.AttendanceLockedAt = null;
            var attendance = await db.Attendances.FirstAsync(item => item.AttendanceId == marked.AttendanceId);
            attendance.IsLocked = true;
            await db.SaveChangesAsync();
        });

        var rowLocked = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "Correcting the mark" });
        var roster = await marked.Manager.GetFromJsonAsync<SessionAttendanceResponse>(
            $"/api/v1/class-sessions/{marked.Session.SessionId}/attendance");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, rowLocked.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Locked, await CodeOfAsync(rowLocked));
        Assert.Equal("Present", roster!.Records.Single().Status);
    }

    [Fact]
    public async Task OnlyTheAssignedCoachOrStaffCanEdit()
    {
        using var marked = await CreateMarkedSessionAsync(44);
        var otherCoachEmail = "att-update-other-coach@example.test";
        var otherCoachUser = await TestApiFactory.CreateUserAsync(marked.Factory, otherCoachEmail, "Coach");
        await CreateCoachEmployeeAsync(marked.Manager, otherCoachEmail, otherCoachUser.Id, 45);
        using var otherCoach = await TestApiFactory.ClientForAsync(
            marked.Factory,
            otherCoachEmail,
            TestApiFactory.Password);

        var byMember = await marked.Member.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "Member marking themselves" });
        var byOtherCoach = await otherCoach.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "Not my session" });
        var byAssignedCoach = await marked.Coach.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Excused", reason = "Member called ahead" });

        Assert.Equal(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Forbidden, await CodeOfAsync(byMember));
        Assert.Equal(HttpStatusCode.Forbidden, byOtherCoach.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byAssignedCoach.StatusCode);
        Assert.Equal("Excused", (await byAssignedCoach.Content.ReadFromJsonAsync<AttendanceResponse>())!.Status);
    }

    [Fact]
    public async Task UpdatingAnUnknownAttendanceReturnsNotFound()
    {
        using var marked = await CreateMarkedSessionAsync(46);

        var response = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{Guid.NewGuid()}",
            new { status = "Present", reason = "Unknown row" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(AttendanceErrorCodes.NotFound, await CodeOfAsync(response));
    }

    [Fact]
    public async Task UpdateRejectsAnUnknownStatusBadTimesAndLongNotes()
    {
        using var marked = await CreateMarkedSessionAsync(47);

        var badStatus = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Holiday", reason = "Typo" });
        var badTimes = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new
            {
                status = "Present",
                checkInAt = DateTimeOffset.UtcNow,
                checkOutAt = DateTimeOffset.UtcNow.AddMinutes(-15),
                reason = "Wrong times",
            });
        var longNotes = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Present", notes = new string('a', 501), reason = "Long note" });

        Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);
        Assert.Equal(AttendanceErrorCodes.ValidationError, await CodeOfAsync(badStatus));
        Assert.Equal(HttpStatusCode.BadRequest, badTimes.StatusCode);
        Assert.Equal(AttendanceErrorCodes.ValidationError, await CodeOfAsync(badTimes));
        Assert.Equal(HttpStatusCode.BadRequest, longNotes.StatusCode);
        Assert.Equal(AttendanceErrorCodes.ValidationError, await CodeOfAsync(longNotes));
    }

    [Fact]
    public async Task RosterKeepsARecordedRowAfterTheBookingIsCancelled()
    {
        using var marked = await CreateMarkedSessionAsync(48);

        await WithDbAsync(marked.Factory, async db =>
        {
            var booking = await db.Bookings.FirstAsync(item => item.BookingId == marked.Booking.BookingId);
            booking.Status = "Cancelled";
            booking.CancelledAt = DateTime.UtcNow;
            booking.CancelledBy = "system";
            booking.CancellationReason = "Cancelled after the session";
            await db.SaveChangesAsync();
        });

        var roster = await marked.Manager.GetFromJsonAsync<SessionAttendanceResponse>(
            $"/api/v1/class-sessions/{marked.Session.SessionId}/attendance");

        Assert.NotNull(roster);
        var record = Assert.Single(roster.Records);
        Assert.Equal(marked.AttendanceId, record.AttendanceId);
        Assert.Equal("Present", record.Status);
    }

    [Fact]
    public async Task LockingAttendanceFreezesEditsAndNewMarks()
    {
        using var marked = await CreateMarkedSessionAsync(51);

        var locked = await LockAsync(marked.Manager, marked.Session.SessionId, new { reason = "Session finished" });
        var roster = await locked.Content.ReadFromJsonAsync<SessionAttendanceResponse>();
        var edit = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "Late correction" });
        var newMark = await marked.Manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{marked.Session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = marked.Booking.BookingId, status = "Present" } } });

        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.NotNull(roster);
        Assert.True(roster.IsLocked);
        Assert.NotNull(roster.AttendanceLockedAt);
        Assert.True(roster.Records.Single().IsLocked);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, edit.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Locked, await CodeOfAsync(edit));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, newMark.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Locked, await CodeOfAsync(newMark));
    }

    [Fact]
    public async Task OnlyACenterManagerCanUnlockAndItNeedsAReason()
    {
        using var marked = await CreateMarkedSessionAsync(52);

        var lockedByCoach = await LockAsync(
            marked.Coach,
            marked.Session.SessionId,
            new { reason = "Coach closed the register" });
        var unlockedByCoach = await UnlockAsync(
            marked.Coach,
            marked.Session.SessionId,
            new { reason = "Wrong mark" });
        var unlockedWithoutReason = await UnlockAsync(
            marked.Manager,
            marked.Session.SessionId,
            new { reason = "   " });
        var unlocked = await UnlockAsync(
            marked.Manager,
            marked.Session.SessionId,
            new { reason = "Approved correction" });
        var roster = await unlocked.Content.ReadFromJsonAsync<SessionAttendanceResponse>();
        var edit = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Late", reason = "Correction after unlock" });

        Assert.Equal(HttpStatusCode.OK, lockedByCoach.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unlockedByCoach.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Forbidden, await CodeOfAsync(unlockedByCoach));
        Assert.Equal(HttpStatusCode.BadRequest, unlockedWithoutReason.StatusCode);
        Assert.Equal(AttendanceErrorCodes.ValidationError, await CodeOfAsync(unlockedWithoutReason));
        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.NotNull(roster);
        Assert.False(roster.IsLocked);
        Assert.Null(roster.AttendanceLockedAt);
        Assert.False(roster.Records.Single().IsLocked);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);

        using var scope = marked.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var audits = await db.ChangeHistory
            .Where(item => item.RecordId == marked.Session.SessionId
                && (item.Action == "LockAttendance" || item.Action == "UnlockAttendance"))
            .OrderBy(item => item.CreatedAt)
            .ToListAsync();

        Assert.Equal(2, audits.Count);
        Assert.Equal("LockAttendance", audits[0].Action);
        Assert.Equal("UnlockAttendance", audits[1].Action);
        Assert.Equal("Coach closed the register", audits[0].Reason);
        Assert.Equal("Approved correction", audits[1].Reason);
        Assert.Contains("\"IsLocked\":false", audits[0].BeforeJson);
        Assert.Contains("\"IsLocked\":true", audits[1].BeforeJson);
    }

    [Fact]
    public async Task LockingTwiceWritesOneAuditRow()
    {
        using var marked = await CreateMarkedSessionAsync(53);

        var first = await LockAsync(marked.Manager, marked.Session.SessionId, new { reason = "Session finished" });
        var second = await LockAsync(marked.Manager, marked.Session.SessionId, new { reason = "Again" });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.True((await second.Content.ReadFromJsonAsync<SessionAttendanceResponse>())!.IsLocked);

        using var scope = marked.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var lockAudits = await db.ChangeHistory.CountAsync(
            item => item.RecordId == marked.Session.SessionId && item.Action == "LockAttendance");

        Assert.Equal(1, lockAudits);
    }

    [Fact]
    public async Task MembersCannotLockOrUnlockAttendance()
    {
        using var marked = await CreateMarkedSessionAsync(54);

        var lockByMember = await LockAsync(marked.Member, marked.Session.SessionId, new { reason = "Member closing" });
        var unlockByMember = await UnlockAsync(marked.Member, marked.Session.SessionId, new { reason = "Member opening" });

        Assert.Equal(HttpStatusCode.Forbidden, lockByMember.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Forbidden, await CodeOfAsync(lockByMember));
        Assert.Equal(HttpStatusCode.Forbidden, unlockByMember.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Forbidden, await CodeOfAsync(unlockByMember));
    }

    [Fact]
    public async Task LockAndUnlockOnAnUnknownSessionReturnNotFound()
    {
        using var marked = await CreateMarkedSessionAsync(55);
        var unknownSessionId = Guid.NewGuid();

        var lockResponse = await LockAsync(marked.Manager, unknownSessionId, new { reason = "Nothing here" });
        var unlockResponse = await UnlockAsync(marked.Manager, unknownSessionId, new { reason = "Nothing here" });

        Assert.Equal(HttpStatusCode.NotFound, lockResponse.StatusCode);
        Assert.Equal(AttendanceErrorCodes.SessionNotFound, await CodeOfAsync(lockResponse));
        Assert.Equal(HttpStatusCode.NotFound, unlockResponse.StatusCode);
        Assert.Equal(AttendanceErrorCodes.SessionNotFound, await CodeOfAsync(unlockResponse));
    }

    [Fact]
    public async Task AssignedCoachAndStaffCanEditPtAttendance()
    {
        using var marked = await CreateMarkedPtSessionAsync(61);

        var byStaff = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Late", reason = "Member arrived late" });
        var byCoach = await marked.Coach.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Excused", reason = "Member called ahead" });
        var updatedByStaff = await byStaff.Content.ReadFromJsonAsync<AttendanceResponse>();
        var updatedByCoach = await byCoach.Content.ReadFromJsonAsync<AttendanceResponse>();

        Assert.Equal(HttpStatusCode.OK, byStaff.StatusCode);
        Assert.Equal(HttpStatusCode.OK, byCoach.StatusCode);
        Assert.Equal("Late", updatedByStaff!.Status);
        Assert.Equal("Excused", updatedByCoach!.Status);
        Assert.NotNull(updatedByStaff.PTSessionId);
        Assert.NotNull(updatedByCoach.PTSessionId);
        Assert.Equal(marked.PtSession.PTSessionId, updatedByStaff.PTSessionId);
    }

    [Fact]
    public async Task OtherCoachAndMemberCannotEditPtAttendance()
    {
        using var marked = await CreateMarkedPtSessionAsync(62);
        var otherCoachEmail = "att-pt-other-coach@example.test";
        var otherCoachUser = await TestApiFactory.CreateUserAsync(marked.Factory, otherCoachEmail, "Coach");
        await CreateCoachEmployeeAsync(marked.Manager, otherCoachEmail, otherCoachUser.Id, 63);
        using var otherCoach = await TestApiFactory.ClientForAsync(
            marked.Factory,
            otherCoachEmail,
            TestApiFactory.Password);

        var byMember = await marked.Member.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "Member marking themselves" });
        var byOtherCoach = await otherCoach.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "Not my session" });

        Assert.Equal(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Forbidden, await CodeOfAsync(byMember));
        Assert.Equal(HttpStatusCode.Forbidden, byOtherCoach.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Forbidden, await CodeOfAsync(byOtherCoach));
    }

    [Fact]
    public async Task LockingPtAttendanceFreezesEdits()
    {
        using var marked = await CreateMarkedPtSessionAsync(64);

        var locked = await LockPtAsync(marked.Coach, marked.PtSession.PTSessionId, new { reason = "PT session finished" });
        var roster = await locked.Content.ReadFromJsonAsync<AttendanceResponse>();
        var edit = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Absent", reason = "Late correction" });

        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.NotNull(roster);
        Assert.True(roster.IsLocked);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, edit.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Locked, await CodeOfAsync(edit));
    }

    [Fact]
    public async Task OnlyCenterManagerCanUnlockPtAttendance()
    {
        using var marked = await CreateMarkedPtSessionAsync(65);

        var lockedByCoach = await LockPtAsync(
            marked.Coach,
            marked.PtSession.PTSessionId,
            new { reason = "PT closed the register" });
        var unlockedByCoach = await UnlockPtAsync(
            marked.Coach,
            marked.PtSession.PTSessionId,
            new { reason = "Wrong mark" });
        var unlockedWithoutReason = await UnlockPtAsync(
            marked.Manager,
            marked.PtSession.PTSessionId,
            new { reason = "   " });
        var unlocked = await UnlockPtAsync(
            marked.Manager,
            marked.PtSession.PTSessionId,
            new { reason = "Approved correction" });
        var roster = await unlocked.Content.ReadFromJsonAsync<AttendanceResponse>();
        var edit = await marked.Manager.PatchAsJsonAsync(
            $"/api/v1/attendances/{marked.AttendanceId}",
            new { status = "Late", reason = "Correction after unlock" });

        Assert.Equal(HttpStatusCode.OK, lockedByCoach.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, unlockedByCoach.StatusCode);
        Assert.Equal(AttendanceErrorCodes.Forbidden, await CodeOfAsync(unlockedByCoach));
        Assert.Equal(HttpStatusCode.BadRequest, unlockedWithoutReason.StatusCode);
        Assert.Equal(AttendanceErrorCodes.ValidationError, await CodeOfAsync(unlockedWithoutReason));
        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.NotNull(roster);
        Assert.False(roster.IsLocked);
        Assert.Equal(marked.PtSession.PTSessionId, roster.PTSessionId);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);

        using var scope = marked.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var audits = await db.ChangeHistory
            .Where(item => item.RecordId == marked.AttendanceId
                && (item.Action == "LockPtAttendance" || item.Action == "UnlockPtAttendance"))
            .OrderBy(item => item.CreatedAt)
            .ToListAsync();

        Assert.Equal(2, audits.Count);
        Assert.Equal("LockPtAttendance", audits[0].Action);
        Assert.Equal("UnlockPtAttendance", audits[1].Action);
        Assert.Equal("PT closed the register", audits[0].Reason);
        Assert.Equal("Approved correction", audits[1].Reason);
    }

    [Fact]
    public async Task LockingPtTwiceWritesOneAuditRow()
    {
        using var marked = await CreateMarkedPtSessionAsync(66);

        var first = await LockPtAsync(marked.Coach, marked.PtSession.PTSessionId, new { reason = "PT session finished" });
        var second = await LockPtAsync(marked.Coach, marked.PtSession.PTSessionId, new { reason = "Again" });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.True((await second.Content.ReadFromJsonAsync<AttendanceResponse>())!.IsLocked);

        using var scope = marked.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var lockAudits = await db.ChangeHistory.CountAsync(
            item => item.RecordId == marked.AttendanceId && item.Action == "LockPtAttendance");

        Assert.Equal(1, lockAudits);
    }

    [Fact]
    public async Task LockingAPtWithNoAttendanceReturnsNotFound()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, "att-pt-nosession-a@example.test", "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, "att-pt-nosession-b@example.test", "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "att-pt-nosession-c@example.test", "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, "att-pt-nosession-a@example.test", TestApiFactory.Password);
        using var coach = await TestApiFactory.ClientForAsync(factory, "att-pt-nosession-b@example.test", TestApiFactory.Password);

        var coachEmployee = await CreateCoachEmployeeAsync(manager, "att-pt-nosession-b@example.test", coachUser.Id, 67);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0903000067", memberUser.Id,
            [new { type = "PersonalTraining", isUnlimited = true }]);
        var memberClient = await TestApiFactory.ClientForAsync(factory, "att-pt-nosession-c@example.test", TestApiFactory.Password);

        var booking = await (await memberClient.PostAsJsonAsync("/api/v1/pt/sessions", new
        {
            coachId = coachEmployee.EmployeeId,
            startAt = LocalSlot(3, 18),
            durationMinutes = 60,
        }))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await MovePtSessionToThePastAsync(factory, booking!.PTSessionId);

        var lockResponse = await coach.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/attendance/lock",
            new { reason = "PT finished" });

        Assert.Equal(HttpStatusCode.NotFound, lockResponse.StatusCode);
        Assert.Equal(AttendanceErrorCodes.PtSessionNotFound, await CodeOfAsync(lockResponse));
    }

    [Fact]
    public async Task LockingAnUnknownPtSessionReturnsNotFound()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, "att-pt-unknown-a@example.test", "CenterManager");
        using var manager = await TestApiFactory.ClientForAsync(factory, "att-pt-unknown-a@example.test", TestApiFactory.Password);

        var unknownPtSessionId = Guid.NewGuid();

        var lockResponse = await manager.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{unknownPtSessionId}/attendance/lock",
            new { reason = "Nothing here" });
        var unlockResponse = await manager.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{unknownPtSessionId}/attendance/unlock",
            new { reason = "Nothing here" });

        Assert.Equal(HttpStatusCode.NotFound, lockResponse.StatusCode);
        Assert.Equal(AttendanceErrorCodes.PtSessionNotFound, await CodeOfAsync(lockResponse));
        Assert.Equal(HttpStatusCode.NotFound, unlockResponse.StatusCode);
        Assert.Equal(AttendanceErrorCodes.PtSessionNotFound, await CodeOfAsync(unlockResponse));
    }

    private static Task<HttpResponseMessage> LockPtAsync(HttpClient client, Guid ptSessionId, object body)
        => client.PostAsJsonAsync($"/api/v1/pt/sessions/{ptSessionId}/attendance/lock", body);

    private static Task<HttpResponseMessage> UnlockPtAsync(HttpClient client, Guid ptSessionId, object body)
        => client.PostAsJsonAsync($"/api/v1/pt/sessions/{ptSessionId}/attendance/unlock", body);

    private static async Task<MarkedPtSession> CreateMarkedPtSessionAsync(int seed)
    {
        var factory = TestApiFactory.Create();
        var managerEmail = $"att-pt-manager-{seed}@example.test";
        var memberEmail = $"att-pt-member-{seed}@example.test";
        var coachEmail = $"att-pt-coach-{seed}@example.test";
        var secondCoachEmail = $"att-pt-other-coach-{seed}@example.test";
        var managerUser = await TestApiFactory.CreateUserAsync(factory, managerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, memberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, coachEmail, "Coach");
        var manager = await TestApiFactory.ClientForAsync(factory, managerEmail, TestApiFactory.Password);
        var member = await TestApiFactory.ClientForAsync(factory, memberEmail, TestApiFactory.Password);
        var coach = await TestApiFactory.ClientForAsync(factory, coachEmail, TestApiFactory.Password);

        var coachEmployee = await CreateCoachEmployeeAsync(manager, coachEmail, coachUser.Id, seed);
        await CreateMembershipAsync(factory, manager, managerUser.Id, $"0903{seed:D6}", memberUser.Id,
            [new { type = "PersonalTraining", isUnlimited = true }]);
        var booking = await (await member.PostAsJsonAsync("/api/v1/pt/sessions", new
        {
            coachId = coachEmployee.EmployeeId,
            startAt = LocalSlot(3, 18),
            durationMinutes = 60,
        }))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await MovePtSessionToThePastAsync(factory, booking!.PTSessionId);

        var completed = await coach.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new { status = "Present", notes = "Good session" });
        var ptSession = await completed.Content.ReadFromJsonAsync<PtSessionResponse>();
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.NotNull(ptSession);
        Assert.NotNull(ptSession.AttendanceId);

        return new MarkedPtSession
        {
            Factory = factory,
            Manager = manager,
            Member = member,
            Coach = coach,
            PtSession = ptSession,
            AttendanceId = ptSession.AttendanceId!.Value,
        };
    }

    private sealed class MarkedPtSession : IDisposable
    {
        public required WebApplicationFactory<Program> Factory { get; init; }
        public required HttpClient Manager { get; init; }
        public required HttpClient Member { get; init; }
        public required HttpClient Coach { get; init; }
        public required PtSessionResponse PtSession { get; init; }
        public required Guid AttendanceId { get; init; }

        public void Dispose()
        {
            Coach.Dispose();
            Member.Dispose();
            Manager.Dispose();
            Factory.Dispose();
        }
    }

    private static DateOnly LocalDate(int daysFromNow)
        => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7).Date.AddDays(daysFromNow));

    private static DateTimeOffset LocalSlot(int daysFromNow, int localHour)
        => new(
            DateTime.UtcNow.AddHours(7).Date.AddDays(daysFromNow).AddHours(localHour - 7),
            TimeSpan.Zero);

    private static async Task MovePtSessionToThePastAsync(
        WebApplicationFactory<Program> factory,
        Guid ptSessionId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var session = await db.PTSessions.FirstAsync(item => item.PTSessionId == ptSessionId);
        session.StartAt = DateTime.UtcNow.AddHours(-1);
        session.EndAt = session.StartAt.AddHours(1);
        await db.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> LockAsync(HttpClient client, Guid sessionId, object body)
        => client.PostAsJsonAsync($"/api/v1/class-sessions/{sessionId}/attendance/lock", body);

    private static Task<HttpResponseMessage> UnlockAsync(HttpClient client, Guid sessionId, object body)
        => client.PostAsJsonAsync($"/api/v1/class-sessions/{sessionId}/attendance/unlock", body);

    private static async Task WithDbAsync(
        WebApplicationFactory<Program> factory,
        Func<SportsCenterDbContext, Task> action)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        await action(db);
    }

    /// <summary>
    /// Builds one started session with a confirmed booking whose attendance is already
    /// recorded as Present, which is the state ATT-002 changes.
    /// </summary>
    private static async Task<MarkedSession> CreateMarkedSessionAsync(int seed)
    {
        var factory = TestApiFactory.Create();
        var managerEmail = $"att-update-manager-{seed}@example.test";
        var memberEmail = $"att-update-member-{seed}@example.test";
        var coachEmail = $"att-update-coach-{seed}@example.test";
        var managerUser = await TestApiFactory.CreateUserAsync(factory, managerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, memberEmail, "Member");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, coachEmail, "Coach");
        var manager = await TestApiFactory.ClientForAsync(factory, managerEmail, TestApiFactory.Password);
        var member = await TestApiFactory.ClientForAsync(factory, memberEmail, TestApiFactory.Password);
        var coach = await TestApiFactory.ClientForAsync(factory, coachEmail, TestApiFactory.Password);

        var coachEmployee = await CreateCoachEmployeeAsync(manager, coachEmail, coachUser.Id, seed);
        await CreateMembershipAsync(factory, manager, managerUser.Id, $"0902{seed:D6}", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, coachEmployee.EmployeeId);
        var booking = await (await member.PostAsJsonAsync("/api/v1/bookings", new { sessionId = session.SessionId }))
            .Content.ReadFromJsonAsync<BookingResponse>();
        await StartSessionAsync(factory, session.SessionId);

        var recorded = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session.SessionId}/attendance",
            new { entries = new[] { new { bookingId = booking!.BookingId, status = "Present" } } });
        var roster = await recorded.Content.ReadFromJsonAsync<SessionAttendanceResponse>();
        Assert.Equal(HttpStatusCode.OK, recorded.StatusCode);

        return new MarkedSession
        {
            Factory = factory,
            Manager = manager,
            Member = member,
            Coach = coach,
            Session = session,
            Booking = booking,
            AttendanceId = roster!.Records.Single().AttendanceId!.Value,
        };
    }

    private sealed class MarkedSession : IDisposable
    {
        public required WebApplicationFactory<Program> Factory { get; init; }
        public required HttpClient Manager { get; init; }
        public required HttpClient Member { get; init; }
        public required HttpClient Coach { get; init; }
        public required SessionResponse Session { get; init; }
        public required BookingResponse Booking { get; init; }
        public required Guid AttendanceId { get; init; }

        public void Dispose()
        {
            Coach.Dispose();
            Member.Dispose();
            Manager.Dispose();
            Factory.Dispose();
        }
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
        string memberUserId,
        object[]? benefits = null)
    {
        var planResponse = await manager.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Plan " + phone,
            price = 500000,
            durationValue = 1,
            durationUnit = "Month",
            benefits = benefits ?? new[] { new { type = "GroupClass", isUnlimited = true } },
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
        var purchase = await manager.PostCashMembershipAsync(
            $"/api/v1/members/{member.MemberId}/memberships",
            new { planId = plan!.PlanId, receivedAmount = plan!.Price, receivedByEmployeeId = cashierId });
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
