using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.PT;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class PtSessionsEndpointsTests
{
    private const string ManagerEmail = "pt-manager@example.test";
    private const string CoachEmail = "pt-coach@example.test";
    private const string SecondCoachEmail = "pt-coach-two@example.test";
    private const string MemberEmail = "pt-member@example.test";
    private const string OtherMemberEmail = "pt-member-two@example.test";

    [Fact]
    public async Task MemberBooksAPtSessionAndReadsItBack()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var otherMemberUser = await TestApiFactory.CreateUserAsync(factory, OtherMemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 11);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234561", memberUser.Id);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234562", otherMemberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var otherClient = await TestApiFactory.ClientForAsync(factory, OtherMemberEmail, TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);

        var startAt = LocalSlot(3, 18);
        var created = await memberClient.PostAsJsonAsync("/api/v1/pt/sessions", new
        {
            coachId = coach.EmployeeId,
            startAt,
            durationMinutes = 60,
            location = "Studio 2",
        });
        var session = await created.Content.ReadFromJsonAsync<PtSessionResponse>();
        var mine = await memberClient.GetFromJsonAsync<PtSessionPageResponse>("/api/v1/pt/sessions/my");
        var ownerRead = await memberClient.GetAsync($"/api/v1/pt/sessions/{session!.PTSessionId}");
        var coachRead = await coachClient.GetAsync($"/api/v1/pt/sessions/{session.PTSessionId}");
        var foreignRead = await otherClient.GetAsync($"/api/v1/pt/sessions/{session.PTSessionId}");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Confirmed", session.Status);
        Assert.StartsWith("PT-", session.PTNumber);
        Assert.Equal(startAt.UtcDateTime, session.StartAt);
        Assert.Equal(startAt.AddMinutes(60).UtcDateTime, session.EndAt);
        Assert.Equal("Studio 2", session.Location);
        Assert.Equal("Member 0901234561", session.MemberName);
        Assert.Equal("Coach pt-coach", session.CoachName);
        Assert.Equal(1, mine!.TotalCount);
        Assert.Equal(HttpStatusCode.OK, ownerRead.StatusCode);
        Assert.Equal(HttpStatusCode.OK, coachRead.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignRead.StatusCode);
    }

    [Fact]
    public async Task CoachCannotBeBookedTwiceForTheSameSlot()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var otherMemberUser = await TestApiFactory.CreateUserAsync(factory, OtherMemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 12);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234563", memberUser.Id);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234564", otherMemberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var otherClient = await TestApiFactory.ClientForAsync(factory, OtherMemberEmail, TestApiFactory.Password);

        var first = await memberClient.PostAsJsonAsync("/api/v1/pt/sessions", new
        {
            coachId = coach.EmployeeId,
            startAt = LocalSlot(3, 18),
            durationMinutes = 60,
        });
        var clash = await otherClient.PostAsJsonAsync("/api/v1/pt/sessions", new
        {
            coachId = coach.EmployeeId,
            startAt = LocalSlot(3, 18).AddMinutes(30),
            durationMinutes = 60,
        });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal(PtErrorCodes.CoachTimeConflict, await CodeOfAsync(clash));
    }

    [Fact]
    public async Task InactiveCoachCannotTakePtSessions()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 13);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234565", memberUser.Id);
        await SetCoachStatusAsync(factory, coach.EmployeeId, "Terminated");

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var response = await memberClient.PostAsJsonAsync("/api/v1/pt/sessions", new
        {
            coachId = coach.EmployeeId,
            startAt = LocalSlot(3, 18),
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(PtErrorCodes.CoachNotAvailable, await CodeOfAsync(response));
    }

    [Fact]
    public async Task PtBookingRequiresThePersonalTrainingBenefit()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 14);
        await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0901234566",
            memberUser.Id,
            [new { type = "GroupClass", isUnlimited = true }]);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var response = await memberClient.PostAsJsonAsync("/api/v1/pt/sessions", new
        {
            coachId = coach.EmployeeId,
            startAt = LocalSlot(3, 18),
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(PtErrorCodes.BenefitInvalid, await CodeOfAsync(response));
    }

    [Fact]
    public async Task LimitedPtAllowanceIsEnforced()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 15);
        await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0901234567",
            memberUser.Id,
            [new { type = "PersonalTraining", value = 2, unit = "Session", isUnlimited = false }]);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var first = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 18));
        var second = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 19));
        var third = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 20));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, third.StatusCode);
        Assert.Equal(PtErrorCodes.InsufficientCredit, await CodeOfAsync(third));
    }

    [Fact]
    public async Task MemberCannotHoldTwoOverlappingPtSessions()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var secondCoachUser = await TestApiFactory.CreateUserAsync(factory, SecondCoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 16);
        var secondCoach = await CreateCoachEmployeeAsync(manager, SecondCoachEmail, secondCoachUser.Id, 17);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234568", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var first = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 18));
        var clash = await BookAsync(memberClient, secondCoach.EmployeeId, LocalSlot(3, 18).AddMinutes(30));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal(PtErrorCodes.TimeConflict, await CodeOfAsync(clash));
    }

    [Fact]
    public async Task AvailabilityListsFreeSlotsAndHidesBusyOnes()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 21);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234571", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var localDate = LocalDate(4);
        var booked = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 18));
        var availability = await memberClient.GetFromJsonAsync<PtAvailabilityResponse>(
            $"/api/v1/pt/availability?coachId={coach.EmployeeId}&date={localDate:yyyy-MM-dd}&durationMinutes=60");

        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);
        Assert.NotNull(availability);
        Assert.Equal(420, availability.UtcOffsetMinutes);
        Assert.Equal(60, availability.DurationMinutes);
        Assert.Equal(16, availability.Slots.Count);
        Assert.False(availability.Slots.Single(slot => slot.StartAt == LocalSlot(4, 18).UtcDateTime).IsAvailable);
        Assert.True(availability.Slots.Single(slot => slot.StartAt == LocalSlot(4, 17).UtcDateTime).IsAvailable);
        Assert.True(availability.Slots.Single(slot => slot.StartAt == LocalSlot(4, 19).UtcDateTime).IsAvailable);
    }

    [Fact]
    public async Task AvailabilityRejectsUnknownOrUnavailableCoach()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 22);
        var localDate = LocalDate(4);
        var unknown = await manager.GetAsync(
            $"/api/v1/pt/availability?coachId={Guid.NewGuid()}&date={localDate:yyyy-MM-dd}");

        await SetCoachStatusAsync(factory, coach.EmployeeId, "Terminated");
        var inactive = await manager.GetAsync(
            $"/api/v1/pt/availability?coachId={coach.EmployeeId}&date={localDate:yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(PtErrorCodes.CoachNotFound, await CodeOfAsync(unknown));
        Assert.Equal(HttpStatusCode.Conflict, inactive.StatusCode);
        Assert.Equal(PtErrorCodes.CoachNotAvailable, await CodeOfAsync(inactive));
    }

    [Fact]
    public async Task AvailabilityValidatesDuration()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 23);
        var response = await manager.GetAsync(
            $"/api/v1/pt/availability?coachId={coach.EmployeeId}&date={LocalDate(4):yyyy-MM-dd}&durationMinutes=5");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(PtErrorCodes.ValidationError, await CodeOfAsync(response));
    }

    [Fact]
    public async Task CancellingAPtSessionFreesTheAllowance()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 24);
        await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0901234572",
            memberUser.Id,
            [new { type = "PersonalTraining", value = 1, unit = "Session", isUnlimited = false }]);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();

        var cancelled = await memberClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking!.PTSessionId}/cancel",
            new { reason = "Travel" });
        var cancelledBody = await cancelled.Content.ReadFromJsonAsync<PtSessionResponse>();
        var rebooked = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(5, 18));

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("Cancelled", cancelledBody!.Status);
        Assert.Equal("Travel", cancelledBody.CancellationReason);
        Assert.Equal(HttpStatusCode.Created, rebooked.StatusCode);
    }

    [Fact]
    public async Task CoachMayCancelAndASecondCancelIsRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 25);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234573", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();

        var first = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking!.PTSessionId}/cancel",
            new { reason = "Coach unavailable" });
        var second = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/cancel",
            new { reason = "Again" });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.Equal(PtErrorCodes.AlreadyCancelled, await CodeOfAsync(second));
    }

    [Fact]
    public async Task LateCancellationIsRejectedForMembersButStaffMayCancel()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 26);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234574", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var startAt = SlotInsideTheCancellationWindow();
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, startAt))
            .Content.ReadFromJsonAsync<PtSessionResponse>();

        var memberCancel = await memberClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking!.PTSessionId}/cancel",
            new { reason = "Too late" });
        var staffCancel = await manager.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/cancel",
            new { reason = "Centre exception" });
        var staffBody = await staffCancel.Content.ReadFromJsonAsync<PtSessionResponse>();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, memberCancel.StatusCode);
        Assert.Equal(PtErrorCodes.CancellationExpired, await CodeOfAsync(memberCancel));
        Assert.Equal(HttpStatusCode.OK, staffCancel.StatusCode);
        Assert.Equal("Cancelled", staffBody!.Status);
        Assert.Equal("Centre exception", staffBody.CancellationReason);
    }

    [Fact]
    public async Task BookingsOutsideTheOpeningWindowAreRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 27);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234575", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var lateNight = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 23));
        var tooEarly = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 5));
        var inside = await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 21));

        Assert.Equal(HttpStatusCode.Conflict, lateNight.StatusCode);
        Assert.Equal(PtErrorCodes.SlotUnavailable, await CodeOfAsync(lateNight));
        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);
        Assert.Equal(PtErrorCodes.SlotUnavailable, await CodeOfAsync(tooEarly));
        Assert.Equal(HttpStatusCode.Created, inside.StatusCode);
    }

    [Fact]
    public async Task CoachCancellationRequiresAReason()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 28);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234576", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();

        var withoutReason = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking!.PTSessionId}/cancel",
            new { });
        var withReason = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/cancel",
            new { reason = "Family emergency" });

        Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);
        Assert.Equal(PtErrorCodes.ValidationError, await CodeOfAsync(withoutReason));
        Assert.Equal(HttpStatusCode.OK, withReason.StatusCode);
    }

    [Fact]
    public async Task StatusFilterAcceptsMixedCaseMultiWordStatus()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 29);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234577", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await SetSessionStatusAsync(factory, booking!.PTSessionId, "InProgress");

        var matching = await memberClient.GetFromJsonAsync<PtSessionPageResponse>(
            "/api/v1/pt/sessions/my?status=inprogress");
        var other = await memberClient.GetFromJsonAsync<PtSessionPageResponse>(
            "/api/v1/pt/sessions/my?status=confirmed");

        Assert.Equal(1, matching!.TotalCount);
        Assert.Equal(0, other!.TotalCount);
    }

    [Fact]
    public async Task CoachCompletesAPtSessionAndCreditIsConsumedOnce()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 31);
        var membershipId = await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0901234591",
            memberUser.Id,
            [new { type = "PersonalTraining", value = 2, unit = "Session", isUnlimited = false }]);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await MoveSessionToThePastAsync(factory, booking!.PTSessionId);

        var completed = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new { status = "Late", notes = "Arrived late but trained" });
        var body = await completed.Content.ReadFromJsonAsync<PtSessionResponse>();
        var second = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new { status = "Present" });
        var cancel = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/cancel",
            new { reason = "Too late to change" });

        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.Equal("Completed", body!.Status);
        Assert.Equal("Late", body.AttendanceStatus);
        Assert.NotNull(body.AttendanceId);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.Equal(PtErrorCodes.AlreadyCompleted, await CodeOfAsync(second));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cancel.StatusCode);
        Assert.Equal(PtErrorCodes.AlreadyCompleted, await CodeOfAsync(cancel));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var credit = Assert.Single(db.CreditHistory.Where(item => item.SourceId == booking.PTSessionId));
        Assert.Equal(1, db.CreditHistory.Count(item => item.SourceId == booking.PTSessionId));
        Assert.Equal("Consume", credit.ChangeType);
        Assert.Equal("PT", credit.CreditType);
        Assert.Equal("PTSession", credit.SourceType);
        Assert.Equal(1, credit.Credits);
        Assert.Equal(membershipId, credit.MembershipId);
        Assert.Equal(coachUser.Id, credit.CreatedBy);
    }

    [Fact]
    public async Task CompletingAnUnlimitedBenefitWritesAttendanceWithoutACreditRow()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 32);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234592", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await MoveSessionToThePastAsync(factory, booking!.PTSessionId);

        var checkInAt = DateTimeOffset.UtcNow.AddMinutes(-40);
        var completed = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new
            {
                status = "Present",
                checkInAt,
                checkOutAt = DateTimeOffset.UtcNow,
                notes = "Strong session",
            });
        var readBack = await memberClient.GetFromJsonAsync<PtSessionResponse>(
            $"/api/v1/pt/sessions/{booking.PTSessionId}");

        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.Equal("Completed", readBack!.Status);
        Assert.Equal("Present", readBack.AttendanceStatus);
        Assert.NotNull(readBack.AttendanceId);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var attendance = Assert.Single(db.Attendances.Where(item => item.PTSessionId == booking.PTSessionId));
        Assert.Equal("Present", attendance.Status);
        Assert.Equal("Strong session", attendance.Notes);
        Assert.Equal(coachUser.Id, attendance.RecordedBy);
        Assert.Equal(checkInAt.UtcDateTime, attendance.CheckInAt);
        Assert.False(db.CreditHistory.Any(item => item.SourceId == booking.PTSessionId));
    }

    [Fact]
    public async Task OnlyTheAssignedCoachOrStaffCanCompleteAPtSession()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var secondCoachUser = await TestApiFactory.CreateUserAsync(factory, SecondCoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 33);
        await CreateCoachEmployeeAsync(manager, SecondCoachEmail, secondCoachUser.Id, 34);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234593", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var secondCoachClient = await TestApiFactory.ClientForAsync(
            factory,
            SecondCoachEmail,
            TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await MoveSessionToThePastAsync(factory, booking!.PTSessionId);

        var byMember = await memberClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new { status = "Present" });
        var byOtherCoach = await secondCoachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new { status = "Present" });
        var byAssignedCoach = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new { status = "Present" });

        Assert.Equal(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.Equal(PtErrorCodes.Forbidden, await CodeOfAsync(byMember));
        Assert.Equal(HttpStatusCode.Forbidden, byOtherCoach.StatusCode);
        Assert.Equal(PtErrorCodes.Forbidden, await CodeOfAsync(byOtherCoach));
        Assert.Equal(HttpStatusCode.OK, byAssignedCoach.StatusCode);
    }

    [Fact]
    public async Task CompletionChecksTheSessionStateAndTheStatus()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 35);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234594", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();

        var early = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking!.PTSessionId}/complete",
            new { status = "Present" });

        await MoveSessionToThePastAsync(factory, booking.PTSessionId);
        var absent = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new { status = "Absent" });

        var secondBooking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(5, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{secondBooking!.PTSessionId}/cancel",
            new { reason = "Coach away" });
        var cancelled = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{secondBooking.PTSessionId}/complete",
            new { status = "Present" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, early.StatusCode);
        Assert.Equal(PtErrorCodes.NotStarted, await CodeOfAsync(early));
        Assert.Equal(HttpStatusCode.BadRequest, absent.StatusCode);
        Assert.Equal(PtErrorCodes.ValidationError, await CodeOfAsync(absent));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cancelled.StatusCode);
        Assert.Equal(PtErrorCodes.AlreadyCancelled, await CodeOfAsync(cancelled));
    }

    [Fact]
    public async Task CoachMarksAPtSessionNoShowAndCreditIsConsumedOnce()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 36);
        var membershipId = await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0901234595",
            memberUser.Id,
            [new { type = "PersonalTraining", value = 2, unit = "Session", isUnlimited = false }]);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await MoveSessionToThePastAsync(factory, booking!.PTSessionId);

        var marked = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/noshow",
            new { reason = "Member did not turn up" });
        var body = await marked.Content.ReadFromJsonAsync<PtSessionResponse>();
        var second = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/noshow",
            new { reason = "Again" });
        var complete = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/complete",
            new { status = "Present" });
        var cancel = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/cancel",
            new { reason = "Too late" });

        Assert.Equal(HttpStatusCode.OK, marked.StatusCode);
        Assert.Equal("NoShow", body!.Status);
        Assert.Equal("NoShow", body.AttendanceStatus);
        Assert.NotNull(body.AttendanceId);
        Assert.Equal(coachUser.Id, body.AttendanceRecordedBy);
        Assert.NotNull(body.AttendanceRecordedAt);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.Equal(PtErrorCodes.AlreadyCompleted, await CodeOfAsync(second));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, complete.StatusCode);
        Assert.Equal(PtErrorCodes.AlreadyCompleted, await CodeOfAsync(complete));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cancel.StatusCode);
        Assert.Equal(PtErrorCodes.AlreadyCompleted, await CodeOfAsync(cancel));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var attendance = Assert.Single(db.Attendances.Where(item => item.PTSessionId == booking.PTSessionId));
        Assert.Equal("NoShow", attendance.Status);
        Assert.Equal("Member did not turn up", attendance.Notes);
        Assert.Equal(coachUser.Id, attendance.RecordedBy);
        Assert.False(attendance.IsLocked);

        var credit = Assert.Single(db.CreditHistory.Where(item => item.SourceId == booking.PTSessionId));
        Assert.Equal("Consume", credit.ChangeType);
        Assert.Equal("PT", credit.CreditType);
        Assert.Equal(1, credit.Credits);
        Assert.Equal(membershipId, credit.MembershipId);
        Assert.Equal("PT session no-show.", credit.Reason);
        Assert.Equal(coachUser.Id, credit.CreatedBy);
    }

    [Fact]
    public async Task NoShowLeavesTheCreditAloneWhenThePolicySaysSo()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 37);
        await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0901234596",
            memberUser.Id,
            [new { type = "PersonalTraining", value = 2, unit = "Session", isUnlimited = false }]);
        await SetBookingPolicyAsync(factory, """{"ptNoShowConsumesCredit":false}""");

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(3, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();
        await MoveSessionToThePastAsync(factory, booking!.PTSessionId);

        var marked = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/noshow",
            new { reason = "No show, forgiven by policy" });

        Assert.Equal(HttpStatusCode.OK, marked.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        Assert.Single(db.Attendances.Where(item => item.PTSessionId == booking.PTSessionId));
        Assert.False(db.CreditHistory.Any(item => item.SourceId == booking.PTSessionId));
    }

    [Fact]
    public async Task OnlyTheAssignedCoachOrStaffCanMarkANoShowAndOnlyAfterTheStart()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var coachUser = await TestApiFactory.CreateUserAsync(factory, CoachEmail, "Coach");
        var secondCoachUser = await TestApiFactory.CreateUserAsync(factory, SecondCoachEmail, "Coach");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var coach = await CreateCoachEmployeeAsync(manager, CoachEmail, coachUser.Id, 38);
        await CreateCoachEmployeeAsync(manager, SecondCoachEmail, secondCoachUser.Id, 39);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901234597", memberUser.Id);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var secondCoachClient = await TestApiFactory.ClientForAsync(
            factory,
            SecondCoachEmail,
            TestApiFactory.Password);
        using var coachClient = await TestApiFactory.ClientForAsync(factory, CoachEmail, TestApiFactory.Password);
        var booking = await (await BookAsync(memberClient, coach.EmployeeId, LocalSlot(4, 18)))
            .Content.ReadFromJsonAsync<PtSessionResponse>();

        var early = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking!.PTSessionId}/noshow",
            new { reason = "Not yet" });
        var byMember = await memberClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/noshow",
            new { reason = "I was not there" });
        var byOtherCoach = await secondCoachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/noshow",
            new { reason = "Not my session" });

        await MoveSessionToThePastAsync(factory, booking.PTSessionId);

        var byAssignedCoach = await coachClient.PostAsJsonAsync(
            $"/api/v1/pt/sessions/{booking.PTSessionId}/noshow",
            new { reason = "Member did not turn up" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, early.StatusCode);
        Assert.Equal(PtErrorCodes.NotStarted, await CodeOfAsync(early));
        Assert.Equal(HttpStatusCode.Forbidden, byMember.StatusCode);
        Assert.Equal(PtErrorCodes.Forbidden, await CodeOfAsync(byMember));
        Assert.Equal(HttpStatusCode.Forbidden, byOtherCoach.StatusCode);
        Assert.Equal(PtErrorCodes.Forbidden, await CodeOfAsync(byOtherCoach));
        Assert.Equal(HttpStatusCode.OK, byAssignedCoach.StatusCode);
    }

    private static async Task SetBookingPolicyAsync(
        WebApplicationFactory<Program> factory,
        string valueJson)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var setting = await db.Settings.FirstOrDefaultAsync(item => item.Name == "bookingPolicy");
        if (setting is null)
        {
            db.Settings.Add(new Setting
            {
                Name = "bookingPolicy",
                ValueJson = valueJson,
                UpdatedAt = DateTime.UtcNow,
            });
        }
        else
        {
            setting.ValueJson = valueJson;
            setting.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync();
    }

    private static async Task MoveSessionToThePastAsync(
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

    private static async Task<HttpResponseMessage> BookAsync(
        HttpClient client,
        Guid coachId,
        DateTimeOffset startAt)
        => await client.PostAsJsonAsync("/api/v1/pt/sessions", new
        {
            coachId,
            startAt,
            durationMinutes = 60,
        });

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
            price = 800000,
            durationValue = 1,
            durationUnit = "Month",
            benefits = benefits ?? [new { type = "PersonalTraining", isUnlimited = true }],
        });
        Assert.True(planResponse.IsSuccessStatusCode, await planResponse.Content.ReadAsStringAsync());
        var plan = await planResponse.Content.ReadFromJsonAsync<PlanResponse>();

        var member = await manager.PostAsJsonAsync("/api/v1/members", new
        {
            fullName = "Member " + phone,
            phoneNumber = phone,
            userId = memberUserId,
        });
        Assert.Equal(HttpStatusCode.Created, member.StatusCode);
        var created = await member.Content.ReadFromJsonAsync<MemberResponse>();

        var cashierId = await AddCashierAsync(factory, managerUserId);
        var purchase = await manager.PostCashMembershipAsync(
            $"/api/v1/members/{created!.MemberId}/memberships",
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
            coachProfile = new { specialization = "Personal training", yearsOfExperience = 3, isPublic = true },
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

    private static async Task SetSessionStatusAsync(
        WebApplicationFactory<Program> factory,
        Guid ptSessionId,
        string status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var session = await db.PTSessions.FirstAsync(item => item.PTSessionId == ptSessionId);
        session.Status = status;
        await db.SaveChangesAsync();
    }

    private static async Task SetCoachStatusAsync(
        WebApplicationFactory<Program> factory,
        Guid coachId,
        string status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        var coach = await db.Employees.FirstAsync(item => item.EmployeeId == coachId);
        coach.Status = status;
        await db.SaveChangesAsync();
    }

    private static async Task<string?> CodeOfAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    private static DateOnly LocalDate(int daysFromNow)
        => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7).Date.AddDays(daysFromNow));

    private static DateTimeOffset LocalSlot(int daysFromNow, int localHour)
        => new(
            DateTime.UtcNow.AddHours(7).Date.AddDays(daysFromNow).AddHours(localHour - 7),
            TimeSpan.Zero);

    /// <summary>
    /// A slot that is inside the 06:00-22:00 Asia/Ho_Chi_Minh window and less than the 24-hour
    /// cancellation window away at any time of day, so the test does not depend on when it runs.
    /// </summary>
    private static DateTimeOffset SlotInsideTheCancellationWindow()
    {
        var localNow = DateTime.UtcNow.AddHours(7);
        var localSlot = localNow.AddHours(2);

        // A 60-minute session must also end before 22:00 local time.
        if (localSlot.Hour is < 6 or > 20)
        {
            localSlot = localNow.Date.AddHours(7);
            if (localSlot <= localNow)
            {
                localSlot = localSlot.AddDays(1);
            }
        }

        return new DateTimeOffset(localSlot.AddHours(-7), TimeSpan.Zero);
    }
}
