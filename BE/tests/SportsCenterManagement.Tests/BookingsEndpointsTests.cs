using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Bookings;
using SportsCenterManagement.Application.Contracts.Classes;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Sessions;
using SportsCenterManagement.Application.Contracts.Sports;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class BookingsEndpointsTests
{
    private const string ManagerEmail = "booking-manager@example.test";
    private const string MemberEmail = "booking-member@example.test";
    private const string OtherMemberEmail = "booking-member-two@example.test";

    [Fact]
    public async Task MemberBooksAnOpenSessionAndSeesItEverywhere()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901111111", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, capacity: 10);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var created = await BookAsync(memberClient, session.SessionId);
        var booking = await created.Content.ReadFromJsonAsync<BookingResponse>();
        var mine = await memberClient.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my");
        var availability = await memberClient.GetFromJsonAsync<SessionAvailabilityResponse>(
            $"/api/v1/class-sessions/{session.SessionId}/availability");
        var staffList = await manager.GetFromJsonAsync<BookingPageResponse>(
            $"/api/v1/class-sessions/{session.SessionId}/bookings");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(booking);
        Assert.Equal("Confirmed", booking.Status);
        Assert.StartsWith("BK-", booking.BookingNumber);
        Assert.Equal("Floor Yoga", booking.ClassName);
        Assert.Equal(1, mine!.TotalCount);
        Assert.Equal(9, availability!.RemainingSeats);
        Assert.Equal(1, availability.ConfirmedCount);
        Assert.True(availability.IsBookable);
        Assert.Equal(1, staffList!.TotalCount);
    }

    [Fact]
    public async Task BookingRequiresAnActiveMembership()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var session = await CreateBookableSessionAsync(manager, capacity: 10);
        var member = await CreateMemberAsync(manager, "0902222222", memberUser.Id);

        var withoutMembership = await BookAsync(memberClient, session.SessionId);
        var membershipId = await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0902222222",
            memberUser.Id,
            existingMemberId: member.MemberId);
        var paused = await manager.PostAsJsonAsync($"/api/v1/memberships/{membershipId}/pause", new
        {
            pauseStartAt = DateTime.UtcNow,
            pauseEndAt = DateTime.UtcNow.AddDays(2),
            reason = "Injury",
        });
        var suspendedBooking = await BookAsync(memberClient, session.SessionId);

        Assert.Equal(HttpStatusCode.NotFound, withoutMembership.StatusCode);
        Assert.Equal(BookingErrorCodes.MembershipNotFound, await CodeOfAsync(withoutMembership));
        Assert.Equal(HttpStatusCode.OK, paused.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, suspendedBooking.StatusCode);
        Assert.Equal(BookingErrorCodes.MembershipSuspended, await CodeOfAsync(suspendedBooking));
    }

    [Fact]
    public async Task PlanWithoutGroupClassBenefitCannotBook()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        var session = await CreateBookableSessionAsync(manager, capacity: 10);
        await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0903333333",
            memberUser.Id,
            benefits: [new { type = "GymAccess", isUnlimited = true }]);

        var response = await BookAsync(memberClient, session.SessionId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(BookingErrorCodes.BenefitInvalid, await CodeOfAsync(response));

        var course = await memberClient.PostAsync($"/api/v1/bookings/course/{session.ClassId}", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, course.StatusCode);
        Assert.Equal(BookingErrorCodes.BenefitInvalid, await CodeOfAsync(course));
    }

    [Fact]
    public async Task DuplicateAndOverlappingBookingsAreRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0904444444", memberUser.Id);
        var first = await CreateBookableSessionAsync(manager, capacity: 10, startAt: Slot(4, 10));
        var overlapping = await CreateSessionAsync(manager, first.ClassId, Slot(4, 10).AddMinutes(30));
        var adjacent = await CreateSessionAsync(manager, first.ClassId, Slot(4, 11));

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var booked = await BookAsync(memberClient, first.SessionId);
        var duplicate = await BookAsync(memberClient, first.SessionId);
        var clash = await BookAsync(memberClient, overlapping.SessionId);
        var backToBack = await BookAsync(memberClient, adjacent.SessionId);

        Assert.Equal(HttpStatusCode.Created, booked.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(BookingErrorCodes.Duplicate, await CodeOfAsync(duplicate));
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal(BookingErrorCodes.TimeConflict, await CodeOfAsync(clash));
        Assert.Equal(HttpStatusCode.Created, backToBack.StatusCode);
    }

    [Fact]
    public async Task FullSessionRejectsAndCancellationFreesTheSeat()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var firstUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var secondUser = await TestApiFactory.CreateUserAsync(factory, OtherMemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0905555555", firstUser.Id);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0906666666", secondUser.Id);
        var session = await CreateBookableSessionAsync(manager, capacity: 1);

        using var firstClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var secondClient = await TestApiFactory.ClientForAsync(factory, OtherMemberEmail, TestApiFactory.Password);

        var firstBooking = await BookAsync(firstClient, session.SessionId);
        var firstBody = await firstBooking.Content.ReadFromJsonAsync<BookingResponse>();
        var fullAttempt = await BookAsync(secondClient, session.SessionId);
        var afterFirst = await firstClient.GetFromJsonAsync<SessionAvailabilityResponse>(
            $"/api/v1/class-sessions/{session.SessionId}/availability");

        var cancelled = await firstClient.PostAsJsonAsync(
            $"/api/v1/bookings/{firstBody!.BookingId}/cancel",
            new { reason = "Schedule changed" });
        var afterCancel = await firstClient.GetFromJsonAsync<SessionAvailabilityResponse>(
            $"/api/v1/class-sessions/{session.SessionId}/availability");
        var secondBooking = await BookAsync(secondClient, session.SessionId);

        Assert.Equal(HttpStatusCode.Created, firstBooking.StatusCode);
        Assert.Equal("Full", afterFirst!.Status);
        Assert.Equal(0, afterFirst.RemainingSeats);
        Assert.Equal(HttpStatusCode.Conflict, fullAttempt.StatusCode);
        Assert.Equal(BookingErrorCodes.SessionFull, await CodeOfAsync(fullAttempt));
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("Open", afterCancel!.Status);
        Assert.Equal(1, afterCancel.RemainingSeats);
        Assert.Equal(HttpStatusCode.Created, secondBooking.StatusCode);
    }

    [Fact]
    public async Task MemberCannotCancelSomeoneElsesBooking()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var firstUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var secondUser = await TestApiFactory.CreateUserAsync(factory, OtherMemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0907777777", firstUser.Id);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0908888888", secondUser.Id);
        var session = await CreateBookableSessionAsync(manager, capacity: 10);

        using var firstClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var secondClient = await TestApiFactory.ClientForAsync(factory, OtherMemberEmail, TestApiFactory.Password);

        var booking = await (await BookAsync(firstClient, session.SessionId))
            .Content.ReadFromJsonAsync<BookingResponse>();
        var foreignCancel = await secondClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking!.BookingId}/cancel",
            new { reason = "Not mine" });
        var foreignRead = await secondClient.GetAsync($"/api/v1/bookings/{booking.BookingId}");

        Assert.Equal(HttpStatusCode.Forbidden, foreignCancel.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignRead.StatusCode);
    }

    [Fact]
    public async Task LateCancellationIsRejectedForTheMemberButStaffMayCancel()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0909999999", memberUser.Id);
        var session = await CreateBookableSessionAsync(
            manager,
            capacity: 10,
            startAt: DateTimeOffset.UtcNow.AddHours(2));
        var booking = await (await BookAsync(memberClient, session.SessionId))
            .Content.ReadFromJsonAsync<BookingResponse>();

        var lateCancel = await memberClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking!.BookingId}/cancel",
            new { reason = "Too late" });
        var staffCancel = await manager.PostAsJsonAsync(
            $"/api/v1/bookings/{booking.BookingId}/cancel",
            new { reason = "Centre exception" });
        var staffCancelled = await staffCancel.Content.ReadFromJsonAsync<BookingResponse>();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, lateCancel.StatusCode);
        Assert.Equal(BookingErrorCodes.CancellationExpired, await CodeOfAsync(lateCancel));
        Assert.Equal(HttpStatusCode.OK, staffCancel.StatusCode);
        Assert.Equal("Cancelled", staffCancelled!.Status);
        Assert.Equal("Centre exception", staffCancelled.CancellationReason);
    }

    [Fact]
    public async Task SecondCancelAndUnknownBookingAreRejected()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0910000000", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, capacity: 10);
        var booking = await (await BookAsync(memberClient, session.SessionId))
            .Content.ReadFromJsonAsync<BookingResponse>();

        var first = await memberClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking!.BookingId}/cancel",
            new { reason = "Changed my mind" });
        var second = await memberClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking.BookingId}/cancel",
            new { reason = "Again" });
        var unknown = await memberClient.PostAsJsonAsync(
            $"/api/v1/bookings/{Guid.NewGuid()}/cancel",
            new { reason = "Ghost" });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.Equal(BookingErrorCodes.AlreadyCancelled, await CodeOfAsync(second));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(BookingErrorCodes.NotFound, await CodeOfAsync(unknown));
    }

    [Fact]
    public async Task MemberSeesOnlyPublishedUpcomingSessions()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var sport = await CreateSportAsync(manager, "Pilates");
        var draftClass = await CreateClassAsync(manager, sport.SportId, "Draft Pilates", publish: false);
        var session = await CreateSessionAsync(manager, draftClass.ClassId, Slot(6, 9));

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var beforePublish = await memberClient.GetFromJsonAsync<SessionPageResponse>("/api/v1/class-sessions");
        var published = await manager.PostAsync($"/api/v1/classes/{draftClass.ClassId}/publish", null);
        var afterPublish = await memberClient.GetFromJsonAsync<SessionPageResponse>("/api/v1/class-sessions");

        Assert.NotNull(beforePublish);
        Assert.Equal(0, beforePublish.TotalCount);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        Assert.NotNull(afterPublish);
        Assert.Equal(1, afterPublish.TotalCount);
        Assert.Equal(session.SessionId, afterPublish.Items.Single().SessionId);
    }

    [Fact]
    public async Task BookingAndCancellationPublishOneNotificationEach()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0911111111", memberUser.Id);
        var session = await CreateBookableSessionAsync(manager, capacity: 10);

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var created = await BookAsync(memberClient, session.SessionId);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var booking = await created.Content.ReadFromJsonAsync<BookingResponse>();

        var afterBooking = await memberClient.GetFromJsonAsync<NotificationPageResponse>(
            "/api/v1/notifications?type=NOTI-005");
        Assert.Equal(1, afterBooking!.TotalCount);
        Assert.Equal(booking!.BookingId, Assert.Single(afterBooking.Items).RelatedEntityId);

        // A rejected duplicate booking is a retry of the same event and adds no notification.
        var duplicate = await BookAsync(memberClient, session.SessionId);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(
            1,
            (await memberClient.GetFromJsonAsync<NotificationPageResponse>("/api/v1/notifications?type=NOTI-005"))!.TotalCount);

        var cancelled = await memberClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking.BookingId}/cancel",
            new { reason = "Schedule changed" });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        var cancelNotifications = await memberClient.GetFromJsonAsync<NotificationPageResponse>(
            "/api/v1/notifications?type=NOTI-006");
        Assert.Equal(1, cancelNotifications!.TotalCount);
        Assert.Equal(booking.BookingId, Assert.Single(cancelNotifications.Items).RelatedEntityId);

        var secondCancel = await memberClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking.BookingId}/cancel",
            new { reason = "Again" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, secondCancel.StatusCode);
        Assert.Equal(
            1,
            (await memberClient.GetFromJsonAsync<NotificationPageResponse>("/api/v1/notifications?type=NOTI-006"))!.TotalCount);
    }

    [Fact]
    public async Task LimitedClassAllowanceCountsConfirmedBookingsAndReleasesACancellation()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(
            factory,
            manager,
            managerUser.Id,
            "0912222222",
            memberUser.Id,
            benefits: [new { type = "GroupClass", value = 2, unit = "Session", isUnlimited = false }]);

        var firstSession = await CreateBookableSessionAsync(manager, capacity: 10, startAt: Slot(4, 18));
        var secondSession = await CreateBookableSessionAsync(manager, capacity: 10, startAt: Slot(5, 18));
        var thirdSession = await CreateBookableSessionAsync(manager, capacity: 10, startAt: Slot(6, 18));

        using var memberClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var first = await BookAsync(memberClient, firstSession.SessionId);
        var second = await BookAsync(memberClient, secondSession.SessionId);
        var third = await BookAsync(memberClient, thirdSession.SessionId);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, third.StatusCode);
        Assert.Equal(BookingErrorCodes.InsufficientCredit, await CodeOfAsync(third));

        // Cancelling one booking releases its allowance again.
        var booking = await first.Content.ReadFromJsonAsync<BookingResponse>();
        var cancelled = await memberClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking!.BookingId}/cancel",
            new { reason = "Plan changed" });
        var afterCancel = await BookAsync(memberClient, thirdSession.SessionId);

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.Created, afterCancel.StatusCode);

        // A retry of a session the member already holds is a duplicate, not a spent credit.
        var retry = await BookAsync(memberClient, thirdSession.SessionId);
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
        Assert.Equal(BookingErrorCodes.Duplicate, await CodeOfAsync(retry));
    }

    [Theory]
    [InlineData("FullCourse", 2, 0)]
    [InlineData("Both", 1, 1)]
    [InlineData("SingleSession", 0, 0)]
    public async Task ReceptionistBooksOnlyMissingSessionsForSelectedMember(string mode, int added, int existing)
    {
        using var factory = TestApiFactory.Create();
        var admin = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var user = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var deskEmail = $"desk-{Guid.NewGuid():N}@example.test";
        await TestApiFactory.CreateUserAsync(factory, deskEmail, "Receptionist");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);
        using var desk = await TestApiFactory.ClientForAsync(factory, deskEmail, TestApiFactory.Password);
        using var owner = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var member = await CreateMemberAsync(manager, "0901111131", user.Id);
        await CreateMembershipAsync(factory, manager, admin.Id, member.PhoneNumber, user.Id, existingMemberId: member.MemberId);
        var first = await CreateBookableSessionAsync(manager, 1, Slot(2, 18));
        await CreateSessionAsync(manager, first.ClassId, Slot(3, 18), 1);
        (await manager.PatchAsJsonAsync($"/api/v1/classes/{first.ClassId}", new { registrationType = mode }))
            .EnsureSuccessStatusCode();
        if (existing > 0) (await BookAsync(owner, first.SessionId)).EnsureSuccessStatusCode();

        var path = $"/api/v1/members/{member.MemberId}/bookings/course/{first.ClassId}";
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync(path, null)).StatusCode);
        var result = await desk.PostAsync(path, null);
        if (mode == "SingleSession")
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, result.StatusCode);
            Assert.Equal(BookingErrorCodes.RegistrationType, await CodeOfAsync(result));
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            Assert.Equal(new CourseBookingResponse(added, existing), await result.Content.ReadFromJsonAsync<CourseBookingResponse>());
            var retry = await desk.PostAsync(path, null);
            Assert.Equal(new CourseBookingResponse(0, 2), await retry.Content.ReadFromJsonAsync<CourseBookingResponse>());
        }
        var mine = await owner.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my");
        Assert.Equal(added + existing, mine!.TotalCount);
        Assert.All(mine.Items, b => Assert.Equal(member.MemberId, b.MemberId));
    }

    [Fact]
    public async Task CourseBooksAll24SessionsAndRetryDoesNotDuplicate()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901111123", memberUser.Id);
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var first = await CreateBookableSessionAsync(manager, 1, Slot(1, 18));
        for (var day = 2; day <= 24; day++)
            await CreateSessionAsync(manager, first.ClassId, Slot(day, 18), 1);

        var path = $"/api/v1/bookings/course/{first.ClassId}";
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsync(path, null)).StatusCode);
        var response = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new CourseBookingResponse(24, 0), await response.Content.ReadFromJsonAsync<CourseBookingResponse>());

        var retry = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(new CourseBookingResponse(0, 24), await retry.Content.ReadFromJsonAsync<CourseBookingResponse>());
        var mine = await client.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my?pageSize=100");
        Assert.Equal(24, mine!.TotalCount);
        Assert.Equal(24, mine.Items.Select(b => b.SessionId).Distinct().Count());
        Assert.All(mine.Items, b => Assert.Equal(first.ClassId, b.ClassId));
    }

    [Theory]
    [InlineData(2, 1, BookingErrorCodes.InsufficientCredit)]
    [InlineData(40, 2, BookingErrorCodes.MembershipExpired)]
    public async Task CourseRejectsEntireBatchWhenMembershipCannotCoverIt(int lastDay, int credits, string code)
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901111124", memberUser.Id,
            benefits: [new { type = "GroupClass", value = credits, unit = "Session", isUnlimited = false }]);
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var first = await CreateBookableSessionAsync(manager, 1, Slot(1, 18));
        await CreateSessionAsync(manager, first.ClassId, Slot(lastDay, 18), 1);

        var response = await client.PostAsync($"/api/v1/bookings/course/{first.ClassId}", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(code, await CodeOfAsync(response));
        var mine = await client.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my");
        Assert.Equal(0, mine!.TotalCount);
        var availability = await client.GetFromJsonAsync<SessionAvailabilityResponse>(
            $"/api/v1/class-sessions/{first.SessionId}/availability");
        Assert.Equal(1, availability!.RemainingSeats);
    }

    [Fact]
    public async Task WeeklyQuotaRejectsCourseAtomically()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var member = await CreateMemberAsync(manager, "0901111124", memberUser.Id);
        await CreateMembershipAsync(factory, manager, managerUser.Id, member.PhoneNumber, memberUser.Id,
            benefits: [new { type = "GroupClass", value = 10, weeklyLimit = 1, unit = "Session", isUnlimited = false }],
            existingMemberId: member.MemberId);
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var first = await CreateBookableSessionAsync(manager, 1, Slot(1, 18));
        await CreateSessionAsync(manager, first.ClassId, Slot(1, 20), 1);

        var deskEmail = $"desk-{Guid.NewGuid():N}@example.test";
        await TestApiFactory.CreateUserAsync(factory, deskEmail, "Receptionist");
        using var desk = await TestApiFactory.ClientForAsync(factory, deskEmail, TestApiFactory.Password);
        var atDesk = await desk.PostAsync($"/api/v1/members/{member.MemberId}/bookings/course/{first.ClassId}", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, atDesk.StatusCode);
        Assert.Equal(BookingErrorCodes.InsufficientCredit, await CodeOfAsync(atDesk));

        var response = await client.PostAsync($"/api/v1/bookings/course/{first.ClassId}", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(BookingErrorCodes.InsufficientCredit, await CodeOfAsync(response));
        var mine = await client.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my");
        Assert.Equal(0, mine!.TotalCount);
        var availability = await client.GetFromJsonAsync<SessionAvailabilityResponse>(
            $"/api/v1/class-sessions/{first.SessionId}/availability");
        Assert.Equal(1, availability!.RemainingSeats);
    }

    [Fact]
    public async Task FullLastSessionPreventsPartialCourseAndExistingBookingIsPreserved()
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var firstUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        var secondUser = await TestApiFactory.CreateUserAsync(factory, OtherMemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901111125", firstUser.Id);
        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901111126", secondUser.Id);
        var session = await CreateBookableSessionAsync(manager, capacity: 1, startAt: Slot(2, 18));

        using var firstClient = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        using var secondClient = await TestApiFactory.ClientForAsync(factory, OtherMemberEmail, TestApiFactory.Password);

        await CreateSessionAsync(manager, session.ClassId, Slot(1, 18), 1);
        Assert.Equal(HttpStatusCode.Created, (await BookAsync(firstClient, session.SessionId)).StatusCode);

        var path = $"/api/v1/bookings/course/{session.ClassId}";
        var rejected = await secondClient.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Equal(BookingErrorCodes.SessionFull, await CodeOfAsync(rejected));
        var mine = await secondClient.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my");
        Assert.Empty(mine!.Items);

        var accepted = await firstClient.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(new CourseBookingResponse(1, 1), await accepted.Content.ReadFromJsonAsync<CourseBookingResponse>());
    }

    [Theory]
    [InlineData("SingleSession", true, false)]
    [InlineData("FullCourse", false, true)]
    [InlineData("Both", true, true)]
    public async Task RegistrationTypeControlsBothEndpoints(string mode, bool allowsSingle, bool allowsCourse)
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        await CreateMembershipAsync(factory, manager, managerUser.Id, "0901111127", memberUser.Id);
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var sport = await CreateSportAsync(manager, "Registration test");
        var created = await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport.SportId, className = "Registration " + mode, registrationType = mode,
            defaultCapacity = 10, defaultDurationMinutes = 60,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var course = await created.Content.ReadFromJsonAsync<ClassResponse>();
        Assert.Equal(mode, course!.RegistrationType);
        var path = $"/api/v1/classes/{course.ClassId}";
        (await manager.PostAsync(path + "/publish", null)).EnsureSuccessStatusCode();
        var first = await CreateSessionAsync(manager, course.ClassId, Slot(2, 18));
        await CreateSessionAsync(manager, course.ClassId, Slot(4, 18));
        Assert.Equal(mode, first.RegistrationType);
        var availability = await client.GetFromJsonAsync<SessionAvailabilityResponse>(
            $"/api/v1/class-sessions/{first.SessionId}/availability");
        Assert.Equal(allowsSingle, availability!.IsBookable);

        var one = await BookAsync(client, first.SessionId);
        Assert.Equal(allowsSingle ? HttpStatusCode.Created : HttpStatusCode.UnprocessableEntity, one.StatusCode);
        if (!allowsSingle) Assert.Equal(BookingErrorCodes.RegistrationType, await CodeOfAsync(one));
        var all = await client.PostAsync($"/api/v1/bookings/course/{course.ClassId}", null);
        Assert.Equal(allowsCourse ? HttpStatusCode.OK : HttpStatusCode.UnprocessableEntity, all.StatusCode);
        if (!allowsCourse) Assert.Equal(BookingErrorCodes.RegistrationType, await CodeOfAsync(all));

        var invalid = await manager.PatchAsJsonAsync(path, new { registrationType = "Unknown" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var next = allowsSingle ? "FullCourse" : "SingleSession";
        var updated = await manager.PatchAsJsonAsync(path, new { registrationType = next });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var session = await client.GetFromJsonAsync<SessionResponse>($"/api/v1/class-sessions/{first.SessionId}");
        Assert.Equal(next, session!.RegistrationType);
        var mine = await client.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my");
        Assert.Equal(allowsCourse ? 2 : 1, mine!.TotalCount);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public async Task UpgradePreservesBookingsAndRejectsInsufficientNewAllowance(int allowance, bool allowed)
    {
        using var factory = TestApiFactory.Create();
        var managerUser = await TestApiFactory.CreateUserAsync(factory, ManagerEmail, "CenterManager");
        var memberUser = await TestApiFactory.CreateUserAsync(factory, MemberEmail, "Member");
        using var manager = await TestApiFactory.ClientForAsync(factory, ManagerEmail, TestApiFactory.Password);

        var sourceId = await CreateMembershipAsync(factory, manager, managerUser.Id, "0901111128", memberUser.Id);
        using var client = await TestApiFactory.ClientForAsync(factory, MemberEmail, TestApiFactory.Password);
        var first = await CreateBookableSessionAsync(manager, 10, Slot(2, 18));
        await CreateSessionAsync(manager, first.ClassId, Slot(4, 18));
        (await client.PostAsync($"/api/v1/bookings/course/{first.ClassId}", null)).EnsureSuccessStatusCode();
        var before = await client.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my");
        Assert.Equal(2, before!.TotalCount);
        var created = await manager.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Higher tier", priority = 2, price = 750000, durationValue = 1, durationUnit = "Month",
            benefits = new[] { new { type = "GroupClass", value = allowance, unit = "Session", isUnlimited = false } },
        });
        var plan = await created.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<PlanResponse>();
        var result = await manager.PostCashMembershipAsync($"/api/v1/memberships/{sourceId}/renew",
            new { planId = plan!.PlanId, upgradePrice = plan.Price, receivedAmount = plan.Price });
        var expectedId = sourceId;
        if (allowed)
        {
            var upgraded = await result.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<MembershipResponse>();
            expectedId = upgraded!.MembershipId;
            Assert.NotEqual(sourceId, expectedId);
        }
        else
        {
            Assert.Equal("UPGRADE_UNAVAILABLE", await CodeOfAsync(result));
        }
        var after = await client.GetFromJsonAsync<BookingPageResponse>("/api/v1/bookings/my");
        Assert.Equal(before.Items.Select(b => b.BookingId).Order(), after!.Items.Select(b => b.BookingId).Order());
        Assert.All(after.Items, b => Assert.Equal(expectedId, b.MembershipId));
    }

    private static async Task<Guid> CreateMembershipAsync(
        WebApplicationFactory<Program> factory,
        HttpClient manager,
        string managerUserId,
        string phone,
        string memberUserId,
        object[]? benefits = null,
        Guid? existingMemberId = null)
    {
        var planResponse = await manager.PostAsJsonAsync("/api/v1/plans", new
        {
            name = "Plan " + phone,
            price = 500000,
            durationValue = 1,
            durationUnit = "Month",
            benefits = benefits ?? [new { type = "GroupClass", isUnlimited = true }],
        });
        Assert.True(planResponse.IsSuccessStatusCode, await planResponse.Content.ReadAsStringAsync());
        var plan = await planResponse.Content.ReadFromJsonAsync<PlanResponse>();

        var memberId = existingMemberId
            ?? (await CreateMemberAsync(manager, phone, memberUserId)).MemberId;
        var cashierId = await AddCashierAsync(factory, managerUserId);

        var purchase = await manager.PostCashMembershipAsync($"/api/v1/members/{memberId}/memberships", new
        {
            planId = plan!.PlanId,
            receivedAmount = plan!.Price, receivedByEmployeeId = cashierId,
        });
        Assert.True(purchase.IsSuccessStatusCode, await purchase.Content.ReadAsStringAsync());
        var membership = await purchase.Content.ReadFromJsonAsync<MembershipResponse>();
        Assert.NotNull(membership);
        return membership.MembershipId;
    }

    private static async Task<MemberResponse> CreateMemberAsync(
        HttpClient manager,
        string phoneNumber,
        string userId)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/members", new
        {
            fullName = "Member " + phoneNumber,
            phoneNumber,
            userId,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var member = await response.Content.ReadFromJsonAsync<MemberResponse>();
        Assert.NotNull(member);
        return member;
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

    private static async Task<SportResponse> CreateSportAsync(HttpClient manager, string name)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/sports", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SportResponse>())!;
    }

    private static async Task<ClassResponse> CreateClassAsync(
        HttpClient manager,
        Guid sportId,
        string className,
        bool publish = true)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId,
            className,
            defaultCapacity = 10,
            defaultDurationMinutes = 60,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<ClassResponse>())!;

        if (publish)
        {
            var published = await manager.PostAsync($"/api/v1/classes/{created.ClassId}/publish", null);
            Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        }

        return created;
    }

    private static async Task<SessionResponse> CreateBookableSessionAsync(
        HttpClient manager,
        int capacity,
        DateTimeOffset? startAt = null)
    {
        var sport = await CreateSportAsync(manager, "Yoga " + Guid.NewGuid().ToString("N")[..6]);
        var sportClass = await CreateClassAsync(manager, sport.SportId, "Floor Yoga");
        return await CreateSessionAsync(
            manager,
            sportClass.ClassId,
            startAt ?? Slot(3, 18),
            capacity);
    }

    private static async Task<SessionResponse> CreateSessionAsync(
        HttpClient manager,
        Guid classId,
        DateTimeOffset startAt,
        int? capacity = null)
    {
        var response = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId,
            startAt,
            capacity,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SessionResponse>())!;
    }

    private static async Task<HttpResponseMessage> BookAsync(HttpClient client, Guid sessionId)
        => await client.PostAsJsonAsync("/api/v1/bookings", new { sessionId });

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
