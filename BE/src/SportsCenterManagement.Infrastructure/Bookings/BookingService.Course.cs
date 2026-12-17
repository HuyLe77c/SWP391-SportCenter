using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Bookings;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Bookings;

public sealed partial class BookingService
{
    public async Task<CourseBookingResult> BookCourseAsync(
        Guid classId, BookingActor actor, string? ipAddress, CancellationToken cancellationToken,
        Guid? targetMemberId = null)
    {
        if (targetMemberId.HasValue && !actor.IsStaff)
            return CourseBookingResult.Failure(BookingErrorCodes.Forbidden, "Front desk access required.");

        var member = targetMemberId is Guid memberId
            ? await db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.MemberId == memberId, cancellationToken)
            : await ResolveMemberAsync(actor, cancellationToken);
        if (member is null && targetMemberId.HasValue)
            return CourseBookingResult.Failure(BookingErrorCodes.MemberNotFound, "The member was not found.");
        if (member is null)
            return CourseBookingResult.Failure(BookingErrorCodes.Forbidden, "Member profile required.");

        CourseBookingResult result;
        await using (var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken))
        {
            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                : null;
            try
            {
                result = await ReserveCourseAsync(classId, member.MemberId, cancellationToken);
                if (result.Response is null) return result;
                if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
                return CourseBookingResult.Failure(BookingErrorCodes.ConcurrencyConflict,
                    "Could not reserve the entire course. Refresh and retry.");
            }
        }

        if (result.Response.CreatedCount > 0)
        {
            var message = $"Confirmed {result.Response.CreatedCount} new class bookings.";
            var auditMessage = targetMemberId.HasValue ? $"{message} MemberId: {member.MemberId}" : message;
            await auditWriter.TryWriteAsync(actor.UserId, "BookCourse", "Class", classId,
                auditMessage, ipAddress, null, JsonSerializer.Serialize(result.Response), cancellationToken);
            await notifications.TryPublishAsync(member.UserId, NotificationTypes.BookingConfirmed,
                "Course booking confirmed", message, "Class", classId, cancellationToken);
        }
        return result;
    }

    private async Task<CourseBookingResult> ReserveCourseAsync(
        Guid classId, Guid memberId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var member = await db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.MemberId == memberId, ct);
        if (member?.Status != "Active")
            return CourseBookingResult.Failure(BookingErrorCodes.MemberBlocked, "An active member is required.");

        var course = await db.Classes.AsNoTracking().SingleOrDefaultAsync(c => c.ClassId == classId, ct);
        if (ClassBookingError(course) is { } classError)
            return CourseBookingResult.Failure(classError.ErrorCode!, classError.Detail!);

        if (course!.RegistrationType == RegistrationTypes.SingleSession)
            return CourseBookingResult.Failure(BookingErrorCodes.RegistrationType, "This class only allows individual bookings.");

        var sessions = await db.ClassSessions
            .Where(s => s.ClassId == classId && s.StartAt > now && s.Status != ScheduleRules.Cancelled)
            .OrderBy(s => s.StartAt)
            .Select(s => new
            {
                Session = s,
                Taken = db.Bookings.Count(b => b.SessionId == s.SessionId && b.Status == ScheduleRules.Confirmed),
                Mine = db.Bookings.Any(b => b.SessionId == s.SessionId && b.MemberId == memberId
                    && b.Status == ScheduleRules.Confirmed)
            }).ToListAsync(ct);
        if (sessions.Count == 0)
            return CourseBookingResult.Failure(BookingErrorCodes.SessionClosed, "No upcoming sessions.");

        var pending = sessions.Where(row => !row.Mine).ToArray();
        if (pending.Length == 0)
            return new(new(0, sessions.Count), null, null);

        // One active membership must cover now through the last new session.
        var choice = await ResolveMembershipAsync(member, null, course!.SportId, now,
            pending[^1].Session.StartAt, ct, pending.Select(row => row.Session.StartAt).ToArray());
        if (choice.Failure is { } failure)
            return CourseBookingResult.Failure(failure.ErrorCode!, failure.Detail!);

        DateTime? previousEnd = null;
        foreach (var row in pending)
        {
            var session = row.Session;
            var error = SessionBookingError(session, now) ?? SessionCapacityError(session, row.Taken);
            if (error is not null)
                return CourseBookingResult.Failure(error.ErrorCode!, error.Detail!);
            if (session.StartAt < previousEnd || await HasMemberConflictAsync(memberId, session, ct))
                return CourseBookingResult.Failure(BookingErrorCodes.TimeConflict,
                    $"Schedule conflict on {CentreTime.LocalDate(session.StartAt):yyyy-MM-dd}.");
            previousEnd = session.EndAt;
        }

        foreach (var row in pending)
        {
            db.Bookings.Add(new Booking
            {
                BookingId = Guid.NewGuid(),
                BookingNumber = ScheduleRules.CreateCode("BK", true),
                MemberId = memberId,
                MembershipId = choice.MembershipId!.Value,
                SessionId = row.Session.SessionId,
                Status = ScheduleRules.Confirmed,
                BookedAt = now,
            });
            if (row.Taken + 1 >= row.Session.Capacity) row.Session.Status = ScheduleRules.Full;
        }
        await db.SaveChangesAsync(ct);
        return new(new(pending.Length, sessions.Count - pending.Length), null, null);
    }
}
