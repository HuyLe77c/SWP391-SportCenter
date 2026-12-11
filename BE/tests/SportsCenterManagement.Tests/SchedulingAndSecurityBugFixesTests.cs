using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Bookings;
using SportsCenterManagement.Application.Contracts.Classes;
using SportsCenterManagement.Application.Contracts.Employees;
using SportsCenterManagement.Application.Contracts.Rooms;
using SportsCenterManagement.Application.Contracts.Sessions;
using SportsCenterManagement.Application.Contracts.Sports;
using SportsCenterManagement.Application.Contracts.Workout;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class SchedulingAndSecurityBugFixesTests
{
    private static DateTimeOffset VnSlot(int daysFromNow, int vnHour, int vnMinute = 0)
    {
        var vnOffset = TimeSpan.FromHours(7);
        var localDate = DateTimeOffset.UtcNow.ToOffset(vnOffset).Date.AddDays(daysFromNow);
        return new DateTimeOffset(localDate.Year, localDate.Month, localDate.Day, vnHour, vnMinute, 0, vnOffset);
    }

    [Fact]
    public async Task Bug13RoomConstraintsOnClassSessionsAndDeleteProtection()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "bug13-mgr@example.test", BusinessRoles.CenterManager);
        using var manager = await TestApiFactory.ClientForAsync(factory, "bug13-mgr@example.test", TestApiFactory.Password);

        var roomRes = await manager.PostAsJsonAsync("/api/v1/rooms", new
        {
            code = "RM-13",
            name = "Yoga Studio 13",
            capacity = 10,
        });
        Assert.Equal(HttpStatusCode.Created, roomRes.StatusCode);
        var room = (await roomRes.Content.ReadFromJsonAsync<RoomResponse>())!;

        var sport = await (await manager.PostAsJsonAsync("/api/v1/sports", new { name = "Yoga 13" }))
            .Content.ReadFromJsonAsync<SportResponse>();
        var sportClass = await (await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport!.SportId,
            className = "Yoga Flow 13",
            defaultCapacity = 20,
            defaultDurationMinutes = 60,
        })).Content.ReadFromJsonAsync<ClassResponse>();

        // Outside 06:00-22:00 VN
        var earlyRes = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass!.ClassId,
            roomId = room.RoomId,
            startAt = VnSlot(2, 5, 0),
            capacity = 8,
        });
        Assert.Equal(HttpStatusCode.BadRequest, earlyRes.StatusCode);

        // Exceeds room capacity (15 > 10)
        var overCapRes = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            roomId = room.RoomId,
            startAt = VnSlot(2, 9, 0),
            capacity = 15,
        });
        Assert.Equal(HttpStatusCode.BadRequest, overCapRes.StatusCode);

        // Valid session with RoomId
        var validRes = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            roomId = room.RoomId,
            startAt = VnSlot(2, 9, 0),
            capacity = 8,
        });
        Assert.Equal(HttpStatusCode.Created, validRes.StatusCode);
        var created = (await validRes.Content.ReadFromJsonAsync<SessionResponse>())!;
        Assert.Equal(room.RoomId, created.RoomId);
        Assert.Equal("RM-13", created.RoomCode);
        Assert.Equal("Yoga Studio 13", created.RoomName);

        // Overlapping session in the same room -> 409 Conflict
        var overlapRes = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            roomId = room.RoomId,
            startAt = VnSlot(2, 9, 30),
            capacity = 8,
        });
        Assert.Equal(HttpStatusCode.Conflict, overlapRes.StatusCode);

        // Deleting room with upcoming session -> 409 Conflict
        var deleteRoomRes = await manager.DeleteAsync($"/api/v1/rooms/{room.RoomId}");
        Assert.Equal(HttpStatusCode.Conflict, deleteRoomRes.StatusCode);
    }

    [Fact]
    public async Task RoomlessSessionOutsideOpeningHoursIsRejected()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "no-room-mgr@example.test", BusinessRoles.CenterManager);
        using var manager = await TestApiFactory.ClientForAsync(factory, "no-room-mgr@example.test", TestApiFactory.Password);

        var sport = await (await manager.PostAsJsonAsync("/api/v1/sports", new { name = "Yoga No Room " + Guid.NewGuid().ToString("N")[..6] }))
            .Content.ReadFromJsonAsync<SportResponse>();
        var sportClass = await (await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport!.SportId,
            className = "Early Yoga",
            defaultCapacity = 20,
            defaultDurationMinutes = 60,
        })).Content.ReadFromJsonAsync<ClassResponse>();

        // 05:00 VN is before the centre opens, and there is no room to validate the window.
        var earlyRes = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass!.ClassId,
            startAt = VnSlot(2, 5, 0),
        });
        Assert.Equal(HttpStatusCode.BadRequest, earlyRes.StatusCode);

        var validRes = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            startAt = VnSlot(2, 9, 0),
        });
        Assert.Equal(HttpStatusCode.Created, validRes.StatusCode);
        var created = (await validRes.Content.ReadFromJsonAsync<SessionResponse>())!;
        Assert.Null(created.RoomId);
    }

    [Fact]
    public async Task Bug16RevokeSessionsInvalidatesExistingAccessTokenImmediately()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "bug16-mgr@example.test", BusinessRoles.CenterManager);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "bug16-member@example.test", BusinessRoles.Member);

        using var manager = await TestApiFactory.ClientForAsync(factory, "bug16-mgr@example.test", TestApiFactory.Password);
        using var memberClient = factory.CreateClient();
        var loginRes = await memberClient.PostAsJsonAsync("/api/v1/auth/login", new
        {
            login = "bug16-member@example.test",
            password = TestApiFactory.Password,
        });
        var login = (await loginRes.Content.ReadFromJsonAsync<LoginResponse>())!;
        memberClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, (await memberClient.GetAsync("/api/v1/auth/me")).StatusCode);

        var revokeRes = await manager.PostAsync($"/api/v1/users/{memberUser.Id}/revoke-sessions", null);
        Assert.Equal(HttpStatusCode.NoContent, revokeRes.StatusCode);

        var afterRevoke = await memberClient.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterRevoke.StatusCode);
    }

    [Fact]
    public async Task Bug17CannotBookSessionAfterMembershipExpiresAndBug18StaffCannotCancelStartedSession()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "bug17-mgr@example.test", BusinessRoles.CenterManager);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "bug17-member@example.test", BusinessRoles.Member);
        var memberId = await TestApiFactory.CreateMemberAsync(factory, memberUser.Id, "Bug 17 Member");

        using var manager = await TestApiFactory.ClientForAsync(factory, "bug17-mgr@example.test", TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, "bug17-member@example.test", TestApiFactory.Password);

        var sport = await (await manager.PostAsJsonAsync("/api/v1/sports", new { name = "Pilates 17" }))
            .Content.ReadFromJsonAsync<SportResponse>();
        var sportClass = await (await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport!.SportId,
            className = "Pilates 17 Class",
            defaultCapacity = 10,
            defaultDurationMinutes = 60,
        })).Content.ReadFromJsonAsync<ClassResponse>();
        await manager.PostAsync($"/api/v1/classes/{sportClass!.ClassId}/publish", null);

        var nearSession = await (await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            startAt = VnSlot(1, 10, 0),
        })).Content.ReadFromJsonAsync<SessionResponse>();

        var farSession = await (await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            startAt = VnSlot(10, 10, 0),
        })).Content.ReadFromJsonAsync<SessionResponse>();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var now = DateTime.UtcNow;
            var plan = new Plan
            {
                PlanId = Guid.NewGuid(),
                Code = "SHORT-3D",
                Name = "3-Day Plan",
                Price = 50000m,
                DurationValue = 3,
                DurationUnit = "Day",
                BenefitsJson = "[{\"type\":\"GroupClass\",\"isUnlimited\":true}]",
                IsActive = true,
            };
            var order = new Order
            {
                OrderId = Guid.NewGuid(),
                OrderNumber = "ORD-BUG17",
                MemberId = memberId,
                PlanId = plan.PlanId,
                OrderType = "Membership",
                Subtotal = plan.Price,
                Status = "Paid",
            };
            var payment = new Payment
            {
                PaymentId = Guid.NewGuid(),
                OrderId = order.OrderId,
                PaymentNumber = "PAY-BUG17",
                MemberId = memberId,
                Amount = plan.Price,
                Method = "Cash",
                Status = "Succeeded",
                PaidAt = now,
            };
            var membership = new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-BUG17",
                MemberId = memberId,
                PlanId = plan.PlanId,
                PaymentId = payment.PaymentId,
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = now.AddDays(-1),
                EndAt = now.AddDays(3),
                Status = "Active",
            };
            db.AddRange(plan, order, payment, membership);
            await db.SaveChangesAsync();
        }

        // BUG-17: Booking farSession (day +10 > membership EndAt day +3) is rejected
        var farBookRes = await memberClient.PostAsJsonAsync("/api/v1/bookings", new
        {
            sessionId = farSession!.SessionId,
        });
        Assert.False(farBookRes.IsSuccessStatusCode);

        // Booking nearSession (day +1 <= EndAt day +3) succeeds
        var nearBookRes = await memberClient.PostAsJsonAsync("/api/v1/bookings", new
        {
            sessionId = nearSession!.SessionId,
        });
        Assert.Equal(HttpStatusCode.Created, nearBookRes.StatusCode);
        var booking = (await nearBookRes.Content.ReadFromJsonAsync<BookingResponse>())!;

        // Move session start time to the past to simulate a started session
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var stored = await db.ClassSessions.SingleAsync(x => x.SessionId == nearSession.SessionId);
            stored.StartAt = DateTime.UtcNow.AddMinutes(-30);
            stored.EndAt = DateTime.UtcNow.AddMinutes(30);
            await db.SaveChangesAsync();
        }

        // BUG-18: Staff cannot cancel booking of a started session
        var staffCancelRes = await manager.PostAsJsonAsync($"/api/v1/bookings/{booking.BookingId}/cancel", new
        {
            reason = "Late staff cancel",
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, staffCancelRes.StatusCode);
    }

    [Fact]
    public async Task Bug19To21LockedCoachRejectedFullReopensAndSessionCancelCancelsBookings()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "bug19-mgr@example.test", BusinessRoles.CenterManager);
        var lockedCoachUser = await TestApiFactory.CreateUserAsync(factory, "bug20-coach@example.test", BusinessRoles.Coach);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "bug19-member@example.test", BusinessRoles.Member);
        var memberId = await TestApiFactory.CreateMemberAsync(factory, memberUser.Id, "Bug 19 Member");

        using var manager = await TestApiFactory.ClientForAsync(factory, "bug19-mgr@example.test", TestApiFactory.Password);
        using var memberClient = await TestApiFactory.ClientForAsync(factory, "bug19-member@example.test", TestApiFactory.Password);

        var coachRes = await manager.PostAsJsonAsync("/api/v1/employees", new
        {
            userId = lockedCoachUser.Id,
            fullName = "Locked Coach",
            phoneNumber = "0909111222",
            email = "bug20-coach@example.test",
            position = "Coach",
        });
        Assert.Equal(HttpStatusCode.Created, coachRes.StatusCode);
        var coach = (await coachRes.Content.ReadFromJsonAsync<EmployeeResponse>())!;

        // Lock the coach user account
        await manager.PostAsJsonAsync($"/api/v1/users/{lockedCoachUser.Id}/lock", new { reason = "Policy test" });

        var sport = await (await manager.PostAsJsonAsync("/api/v1/sports", new { name = "Boxing 19" }))
            .Content.ReadFromJsonAsync<SportResponse>();
        var sportClass = await (await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport!.SportId,
            className = "Boxing 19 Class",
            defaultCapacity = 10,
            defaultDurationMinutes = 60,
        })).Content.ReadFromJsonAsync<ClassResponse>();
        await manager.PostAsync($"/api/v1/classes/{sportClass!.ClassId}/publish", null);

        // BUG-20: Assigning locked coach fails
        var lockedCoachSessionRes = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            startAt = VnSlot(2, 14, 0),
            coachId = coach.EmployeeId,
        });
        Assert.Equal(HttpStatusCode.Conflict, lockedCoachSessionRes.StatusCode);

        // Create session with capacity = 1
        var sessionRes = await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass.ClassId,
            startAt = VnSlot(2, 14, 0),
            capacity = 1,
        });
        Assert.Equal(HttpStatusCode.Created, sessionRes.StatusCode);
        var session = (await sessionRes.Content.ReadFromJsonAsync<SessionResponse>())!;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var now = DateTime.UtcNow;
            var plan = new Plan
            {
                PlanId = Guid.NewGuid(),
                Code = "UNLIM-19",
                Name = "Unlimited 19",
                Price = 100000m,
                DurationValue = 1,
                DurationUnit = "Month",
                BenefitsJson = "[{\"type\":\"GroupClass\",\"isUnlimited\":true}]",
                IsActive = true,
            };
            var order = new Order
            {
                OrderId = Guid.NewGuid(),
                OrderNumber = "ORD-BUG19",
                MemberId = memberId,
                PlanId = plan.PlanId,
                OrderType = "Membership",
                Subtotal = plan.Price,
                Status = "Paid",
            };
            var payment = new Payment
            {
                PaymentId = Guid.NewGuid(),
                OrderId = order.OrderId,
                PaymentNumber = "PAY-BUG19",
                MemberId = memberId,
                Amount = plan.Price,
                Method = "Cash",
                Status = "Succeeded",
                PaidAt = now,
            };
            var membership = new Membership
            {
                MembershipId = Guid.NewGuid(),
                MembershipNumber = "MBR-BUG19",
                MemberId = memberId,
                PlanId = plan.PlanId,
                PaymentId = payment.PaymentId,
                PlanNameAtPurchase = plan.Name,
                PriceAtPurchase = plan.Price,
                BenefitsAtPurchaseJson = plan.BenefitsJson,
                StartAt = now.AddDays(-1),
                EndAt = now.AddDays(30),
                Status = "Active",
            };
            db.AddRange(plan, order, payment, membership);
            await db.SaveChangesAsync();
        }

        var bookRes = await memberClient.PostAsJsonAsync("/api/v1/bookings", new { sessionId = session.SessionId });
        Assert.Equal(HttpStatusCode.Created, bookRes.StatusCode);
        var booking = (await bookRes.Content.ReadFromJsonAsync<BookingResponse>())!;

        var fullSession = await manager.GetFromJsonAsync<SessionResponse>($"/api/v1/class-sessions/{session.SessionId}");
        Assert.Equal("Full", fullSession!.Status);

        // BUG-21: Increasing capacity on a Full session reopens it to Open
        var updateCapRes = await manager.PatchAsJsonAsync($"/api/v1/class-sessions/{session.SessionId}", new { capacity = 3 });
        Assert.Equal(HttpStatusCode.OK, updateCapRes.StatusCode);
        var reopened = (await updateCapRes.Content.ReadFromJsonAsync<SessionResponse>())!;
        Assert.Equal("Open", reopened.Status);

        // BUG-19: Cancelling the session cancels confirmed bookings and exposes SessionStatus
        var cancelSessionRes = await manager.PostAsJsonAsync($"/api/v1/class-sessions/{session.SessionId}/cancel", new
        {
            reason = "Instructor unavailable",
        });
        Assert.Equal(HttpStatusCode.OK, cancelSessionRes.StatusCode);

        var fetchedBooking = await memberClient.GetFromJsonAsync<BookingResponse>($"/api/v1/bookings/{booking.BookingId}");
        Assert.NotNull(fetchedBooking);
        Assert.Equal("Cancelled", fetchedBooking.Status);
        Assert.Equal("Cancelled", fetchedBooking.SessionStatus);
    }

    [Fact]
    public async Task Bug08MemberCanOnlyReadVisibleWorkoutPlansAndResults()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "bug08-manager@example.test", BusinessRoles.CenterManager);
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "bug08-member@example.test", BusinessRoles.Member);
        var memberId = await TestApiFactory.CreateMemberAsync(factory, memberUser.Id, "Bug 08 Member");

        using var memberClient = await TestApiFactory.ClientForAsync(factory, "bug08-member@example.test", TestApiFactory.Password);

        Guid visiblePlanId;
        Guid hiddenPlanId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var visiblePlan = new WorkoutPlan
            {
                WorkoutPlanId = Guid.NewGuid(),
                MemberId = memberId,
                CoachId = Guid.NewGuid(),
                Name = "Visible Plan",
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Status = "Active",
                VisibleToMember = true,
                ExercisesAndResultsJson = "[]",
                CreatedAt = DateTime.UtcNow,
            };
            var hiddenPlan = new WorkoutPlan
            {
                WorkoutPlanId = Guid.NewGuid(),
                MemberId = memberId,
                CoachId = Guid.NewGuid(),
                Name = "Hidden Plan",
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Status = "Draft",
                VisibleToMember = false,
                ExercisesAndResultsJson = "[]",
                CreatedAt = DateTime.UtcNow,
            };
            db.WorkoutPlans.AddRange(visiblePlan, hiddenPlan);
            visiblePlanId = visiblePlan.WorkoutPlanId;
            hiddenPlanId = hiddenPlan.WorkoutPlanId;
            await db.SaveChangesAsync();
        }

        var list = await memberClient.GetFromJsonAsync<WorkoutPlanPageResponse>("/api/v1/workout-plans");
        Assert.NotNull(list);
        Assert.Single(list.Items);
        Assert.Equal("Visible Plan", list.Items.Single().Name);

        Assert.Equal(HttpStatusCode.OK, (await memberClient.GetAsync($"/api/v1/workout-plans/{visiblePlanId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync($"/api/v1/workout-plans/{hiddenPlanId}")).StatusCode);

        var history = await memberClient.GetFromJsonAsync<
            SportsCenterManagement.Application.Contracts.Members.MemberHistoryResponse>(
            $"/api/v1/members/{memberId}/history?group=workout-plans");
        Assert.NotNull(history);
        Assert.Single(history.Items);
        Assert.Equal(visiblePlanId, history.Items.Single().Id);
    }

    [Fact]
    public async Task Bug09CannotLockAttendanceForFutureSession()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "bug09-manager@example.test", BusinessRoles.CenterManager);
        using var manager = await TestApiFactory.ClientForAsync(factory, "bug09-manager@example.test", TestApiFactory.Password);

        var sport = await (await manager.PostAsJsonAsync("/api/v1/sports", new { name = "Yoga 09" }))
            .Content.ReadFromJsonAsync<SportResponse>();
        var sportClass = await (await manager.PostAsJsonAsync("/api/v1/classes", new
        {
            sportId = sport!.SportId,
            className = "Yoga 09 Class",
            defaultCapacity = 10,
            defaultDurationMinutes = 60,
        })).Content.ReadFromJsonAsync<ClassResponse>();

        var session = await (await manager.PostAsJsonAsync("/api/v1/class-sessions", new
        {
            classId = sportClass!.ClassId,
            startAt = VnSlot(2, 15, 0),
        })).Content.ReadFromJsonAsync<SessionResponse>();

        var lockRes = await manager.PostAsJsonAsync(
            $"/api/v1/class-sessions/{session!.SessionId}/attendance/lock",
            new { reason = "Too early" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, lockRes.StatusCode);
    }
}

