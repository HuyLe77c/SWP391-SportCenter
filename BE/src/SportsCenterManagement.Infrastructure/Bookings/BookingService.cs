using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Bookings;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Memberships;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;
using SportsCenterManagement.Infrastructure.Settings;

namespace SportsCenterManagement.Infrastructure.Bookings;

public sealed partial class BookingService(
    SportsCenterDbContext db,
    AuditWriter auditWriter,
    NotificationPublisher notifications) : IBookingService
{
    private const int DefaultCancelBeforeHours = 12;

    public async Task<BookingResult> CreateAsync(
        CreateBookingRequest request,
        BookingActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var now = DateTime.UtcNow;

        Member? member;
        if (actor.IsStaff && request.MemberId is { } staffMemberId)
        {
            // Section 3.5: reception may book on behalf of a member. The member identity for a
            // member account is still taken from the token, never from the request body.
            member = await db.Members
                .FirstOrDefaultAsync(item => item.MemberId == staffMemberId, cancellationToken);
            if (member is null)
            {
                return BookingResult.Failure(
                    BookingErrorCodes.MemberNotFound,
                    "The member was not found.");
            }
        }
        else
        {
            member = await ResolveMemberAsync(actor, cancellationToken);
            if (member is null)
            {
                return BookingResult.Failure(
                    BookingErrorCodes.Forbidden,
                    "The signed-in account is not linked to a member profile.");
            }
        }

        if (member.Status != "Active")
        {
            return BookingResult.Failure(
                BookingErrorCodes.MemberBlocked,
                $"A member with status {member.Status} cannot book a class.");
        }

        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == request.SessionId, cancellationToken);

        if (session is null)
        {
            return BookingResult.Failure(
                BookingErrorCodes.SessionNotFound,
                "The class session was not found.");
        }

        if (SessionBookingError(session, now) is { } sessionError)
        {
            return sessionError;
        }

        var sportClass = await db.Classes
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ClassId == session.ClassId, cancellationToken);

        if (ClassBookingError(sportClass) is { } classError)
        {
            return classError;
        }

        if (sportClass!.RegistrationType == RegistrationTypes.FullCourse)
            return BookingResult.Failure(BookingErrorCodes.RegistrationType, "This class requires full course registration.");

        // Checked before the membership allowance: retrying a booking the member already holds
        // must say duplicate, not spend or report the last credit.
        if (await db.Bookings.AnyAsync(
                booking => booking.MemberId == member.MemberId
                    && booking.SessionId == session.SessionId
                    && booking.Status == ScheduleRules.Confirmed,
                cancellationToken))
        {
            return BookingResult.Failure(
                BookingErrorCodes.Duplicate,
                "The member already has a confirmed booking for this session.");
        }

        var membership = await ResolveMembershipAsync(
            member,
            request.MembershipId,
            sportClass!.SportId,
            now,
            session.StartAt,
            cancellationToken);

        if (membership.Failure is not null)
        {
            return membership.Failure;
        }

        if (await HasMemberConflictAsync(member.MemberId, session, cancellationToken))
        {
            return BookingResult.Failure(
                BookingErrorCodes.TimeConflict,
                "The member already has a confirmed booking that overlaps this session.");
        }

        var booking = new Booking
        {
            BookingId = Guid.NewGuid(),
            BookingNumber = ScheduleRules.CreateCode("BK", true),
            SessionId = session.SessionId,
            MemberId = member.MemberId,
            MembershipId = membership.MembershipId!.Value,
            Status = ScheduleRules.Confirmed,
            BookedAt = now,
        };

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        // Counted inside the transaction so two simultaneous requests cannot both take
        // the last seat; the filtered unique index is the second line of defence.
        var confirmedCount = await db.Bookings.CountAsync(
            item => item.SessionId == session.SessionId && item.Status == ScheduleRules.Confirmed,
            cancellationToken);

        if (SessionCapacityError(session, confirmedCount) is { } capacityError)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            return capacityError;
        }

        db.Bookings.Add(booking);
        if (session.Status == ScheduleRules.Open && confirmedCount + 1 >= session.Capacity)
        {
            session.Status = ScheduleRules.Full;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            db.Entry(booking).State = EntityState.Detached;

            var duplicate = await db.Bookings.AsNoTracking().AnyAsync(
                item => item.MemberId == member.MemberId
                    && item.SessionId == session.SessionId
                    && item.Status == ScheduleRules.Confirmed,
                cancellationToken);

            return duplicate
                ? BookingResult.Failure(
                    BookingErrorCodes.Duplicate,
                    "The member already has a confirmed booking for this session.")
                : BookingResult.Failure(
                    BookingErrorCodes.SessionFull,
                    "The class session has reached its capacity.");
        }

        var response = await ToResponseAsync(booking.BookingId, cancellationToken);
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "CreateBooking",
            "Booking",
            booking.BookingId,
            "Class booking confirmed.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        await notifications.TryPublishAsync(
            member.UserId,
            NotificationTypes.BookingConfirmed,
            "Class booking confirmed",
            $"Booking {booking.BookingNumber} for the class on {CentreTime.LocalDate(session.StartAt):yyyy-MM-dd} is confirmed.",
            "Booking",
            booking.BookingId,
            cancellationToken);

        return BookingResult.Success(response!);
    }

    public async Task<BookingListResult> ListMineAsync(
        BookingQuery query,
        BookingActor actor,
        CancellationToken cancellationToken = default)
    {
        var member = await ResolveMemberAsync(actor, cancellationToken);
        if (member is null)
        {
            return BookingListResult.Failure(
                BookingErrorCodes.Forbidden,
                "The signed-in account is not linked to a member profile.");
        }

        var bookings = BookingsWithDetails().Where(booking => booking.MemberId == member.MemberId);
        return await ToPageAsync(bookings, query, cancellationToken);
    }

    public async Task<BookingResult> GetAsync(
        Guid bookingId,
        BookingActor actor,
        CancellationToken cancellationToken = default)
    {
        var booking = await BookingsWithDetails()
            .FirstOrDefaultAsync(item => item.BookingId == bookingId, cancellationToken);

        if (booking is null)
        {
            return BookingResult.Failure(BookingErrorCodes.NotFound, "The booking was not found.");
        }

        if (!actor.IsStaff && !await OwnsMemberAsync(booking.MemberId, actor.UserId, cancellationToken))
        {
            return BookingResult.Failure(
                BookingErrorCodes.Forbidden,
                "A member can only read their own bookings.");
        }

        return BookingResult.Success(booking);
    }

    public async Task<BookingResult> CancelAsync(
        Guid bookingId,
        CancelBookingRequest request,
        BookingActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var booking = await db.Bookings
            .FirstOrDefaultAsync(item => item.BookingId == bookingId, cancellationToken);

        if (booking is null)
        {
            return BookingResult.Failure(BookingErrorCodes.NotFound, "The booking was not found.");
        }

        if (!actor.IsStaff && !await OwnsMemberAsync(booking.MemberId, actor.UserId, cancellationToken))
        {
            return BookingResult.Failure(
                BookingErrorCodes.Forbidden,
                "A member can only cancel their own booking.");
        }

        if (booking.Status == ScheduleRules.Cancelled)
        {
            return BookingResult.Failure(
                BookingErrorCodes.AlreadyCancelled,
                "The booking is already cancelled.");
        }

        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == booking.SessionId, cancellationToken);

        var now = DateTime.UtcNow;
        var reason = ScheduleRules.Trim(request.Reason);

        if (session is not null
            && session.Status != ScheduleRules.Cancelled
            && (ScheduleRules.HasStarted(session.StartAt, now) || ScheduleRules.IsFinished(session.Status)))
        {
            return BookingResult.Failure(
                BookingErrorCodes.CancellationExpired,
                "The session already started; the booking can no longer be cancelled.");
        }

        if (actor.IsStaff)
        {
            reason ??= "Cancelled by staff.";
        }
        else
        {
            reason ??= "Cancelled by the member.";

            if (session is not null && session.Status != ScheduleRules.Cancelled)
            {
                var deadline = await PolicySettings.IntAsync(
                    db,
                    "classCancelBeforeHours",
                    DefaultCancelBeforeHours,
                    cancellationToken);
                if (session.StartAt - now < TimeSpan.FromHours(deadline))
                {
                    return BookingResult.Failure(
                        BookingErrorCodes.CancellationExpired,
                        $"A member can only cancel at least {deadline} hour(s) before the session.");
                }
            }
        }

        var before = await ToResponseAsync(bookingId, cancellationToken);

        booking.Status = ScheduleRules.Cancelled;
        booking.CancelledAt = now;
        booking.CancelledBy = actor.UserId;
        booking.CancellationReason = reason;

        // The cancelled row is still Confirmed in the database at this point, hence -1.
        if (session is not null && session.Status == ScheduleRules.Full && session.Capacity > 0)
        {
            var confirmedCount = await db.Bookings.CountAsync(
                item => item.SessionId == session.SessionId && item.Status == ScheduleRules.Confirmed,
                cancellationToken);

            if (confirmedCount - 1 < session.Capacity)
            {
                session.Status = ScheduleRules.Open;
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return BookingResult.Failure(
                BookingErrorCodes.ConcurrencyConflict,
                "The booking was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(bookingId, cancellationToken);
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "CancelBooking",
            "Booking",
            booking.BookingId,
            reason,
            ipAddress,
            JsonSerializer.Serialize(before),
            JsonSerializer.Serialize(response),
            cancellationToken);

        var memberUserId = await db.Members
            .AsNoTracking()
            .Where(item => item.MemberId == booking.MemberId)
            .Select(item => item.UserId)
            .FirstOrDefaultAsync(cancellationToken);

        await notifications.TryPublishAsync(
            memberUserId,
            NotificationTypes.BookingCancelled,
            "Class booking cancelled",
            $"Booking {booking.BookingNumber} was cancelled.",
            "Booking",
            booking.BookingId,
            cancellationToken);

        return BookingResult.Success(response!);
    }

    public async Task<BookingListResult> ListForSessionAsync(
        Guid sessionId,
        BookingQuery query,
        BookingActor actor,
        CancellationToken cancellationToken = default)
    {
        if (!await db.ClassSessions.AnyAsync(
                session => session.SessionId == sessionId,
                cancellationToken))
        {
            return BookingListResult.Failure(
                BookingErrorCodes.SessionNotFound,
                "The class session was not found.");
        }

        if (!actor.IsStaff && !await IsAssignedCoachAsync(sessionId, actor.UserId, cancellationToken))
        {
            return BookingListResult.Failure(
                BookingErrorCodes.Forbidden,
                "Only staff or the coach assigned to the session can read its bookings.");
        }

        var bookings = BookingsWithDetails().Where(booking => booking.SessionId == sessionId);
        return await ToPageAsync(bookings, query, cancellationToken);
    }

    public async Task<AvailabilityResult> GetAvailabilityAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await db.ClassSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return AvailabilityResult.Failure(
                BookingErrorCodes.SessionNotFound,
                "The class session was not found.");
        }

        var confirmedCount = await db.Bookings.CountAsync(
            booking => booking.SessionId == sessionId && booking.Status == ScheduleRules.Confirmed,
            cancellationToken);

        var sportClass = await db.Classes.AsNoTracking()
            .FirstOrDefaultAsync(item => item.ClassId == session.ClassId, cancellationToken);

        return AvailabilityResult.Success(new SessionAvailabilityResponse
        {
            SessionId = session.SessionId,
            Status = session.Status,
            StartAt = session.StartAt,
            EndAt = session.EndAt,
            Capacity = session.Capacity,
            ConfirmedCount = confirmedCount,
            RemainingSeats = Math.Max(0, session.Capacity - confirmedCount),
            IsBookable = SessionBookingError(session, DateTime.UtcNow) is null
                && ClassBookingError(sportClass) is null
                && sportClass!.RegistrationType != RegistrationTypes.FullCourse
                && SessionCapacityError(session, confirmedCount) is null,
        });
    }

    private static BookingResult? ClassBookingError(SportClass? sportClass)
    {
        if (sportClass is null)
            return BookingResult.Failure(BookingErrorCodes.ClassNotFound, "The class was not found.");
        return sportClass.Status != ScheduleRules.Published
            ? BookingResult.Failure(BookingErrorCodes.SessionClosed, "The class is not published for booking.")
            : null;
    }

    private static BookingResult? SessionCapacityError(ClassSession session, int confirmedCount)
        => confirmedCount >= session.Capacity
            ? BookingResult.Failure(BookingErrorCodes.SessionFull, "The class session has reached its capacity.")
            : null;

    /// <summary>
    /// The session has to be open, in the future and not cancelled. Capacity is checked
    /// separately because it is counted again inside the booking transaction.
    /// </summary>
    private static BookingResult? SessionBookingError(ClassSession session, DateTime now)
    {
        if (session.Status == ScheduleRules.Cancelled)
        {
            return BookingResult.Failure(
                BookingErrorCodes.SessionCancelled,
                "The class session was cancelled.");
        }

        if (session.Status == ScheduleRules.Full)
        {
            return BookingResult.Failure(
                BookingErrorCodes.SessionFull,
                "The class session has reached its capacity.");
        }

        if (session.Status != ScheduleRules.Open)
        {
            return BookingResult.Failure(
                BookingErrorCodes.SessionClosed,
                "The class session is not open for booking.");
        }

        if (ScheduleRules.HasStarted(session.StartAt, now))
        {
            return BookingResult.Failure(
                BookingErrorCodes.SessionClosed,
                "The class session already started.");
        }

        return null;
    }

    private async Task<MembershipChoice> ResolveMembershipAsync(
        Member member,
        Guid? requestedMembershipId,
        Guid sportId,
        DateTime now,
        DateTime sessionStartAt,
        CancellationToken cancellationToken,
        DateTime[]? courseStarts = null)
    {
        var access = await MembershipAccess.ResolveAsync(
            db,
            member.MemberId,
            requestedMembershipId,
            now,
            cancellationToken,
            sessionStartAt);

        var membership = access.Membership;
        if (membership is null)
        {
            return MembershipChoice.Rejected(access.ErrorCode!, access.Detail!);
        }

        var benefits = MembershipAccess.Benefits(membership);
        var groupClass = MembershipAccess.FindBenefit(benefits, MembershipUsage.GroupClassBenefit);

        if (groupClass is null)
        {
            return MembershipChoice.Rejected(
                BookingErrorCodes.BenefitInvalid,
                "The membership does not include group classes.");
        }

        var requiredSessions = courseStarts?.Length ?? 1;
        if (groupClass.WeeklyLimit is int limit &&
            !await MembershipUsage.FitsWeeksAsync(db, membership.MembershipId,
                courseStarts ?? [sessionStartAt], limit, cancellationToken))
            return MembershipChoice.Rejected(BookingErrorCodes.InsufficientCredit,
                $"Đã vượt giới hạn {limit} buổi mỗi tuần (thứ Hai đến Chủ nhật).");

        if (!groupClass.IsUnlimited && (groupClass.Value.HasValue || groupClass.WeeklyLimit is null))
        {
            var allowance = groupClass.Value ?? 0;
            if (allowance <= 0)
            {
                return MembershipChoice.Rejected(
                    BookingErrorCodes.InsufficientCredit,
                    "The membership has no remaining class allowance.");
            }

            var committed = await MembershipUsage.CommittedAsync(
                db,
                membership.MembershipId,
                groupClass.Type,
                cancellationToken);

            if (allowance - committed < requiredSessions)
            {
                return MembershipChoice.Rejected(
                    BookingErrorCodes.InsufficientCredit,
                    requiredSessions == 1
                        ? $"The membership has used all {allowance} class session(s)."
                        : $"The membership needs {requiredSessions} remaining class sessions.");
            }
        }

        if (!await MembershipAccess.CoversSportAsync(db, benefits, sportId, cancellationToken))
        {
            return MembershipChoice.Rejected(
                BookingErrorCodes.BenefitInvalid,
                "The membership does not cover this sport.");
        }

        return new MembershipChoice(membership.MembershipId, null);
    }


    private async Task<bool> HasMemberConflictAsync(
        Guid memberId,
        ClassSession target,
        CancellationToken cancellationToken)
        => await db.PTSessions.AnyAsync(session => session.MemberId == memberId
                && (session.Status == ScheduleRules.Confirmed || session.Status == ScheduleRules.InProgress)
                && session.StartAt < target.EndAt && session.EndAt > target.StartAt, cancellationToken)
        || await db.Bookings
            .Where(booking => booking.MemberId == memberId && booking.Status == ScheduleRules.Confirmed)
            .Join(
                db.ClassSessions,
                booking => booking.SessionId,
                session => session.SessionId,
                (booking, session) => session)
            .AnyAsync(
                session => session.SessionId != target.SessionId
                    && session.Status != ScheduleRules.Cancelled
                    && session.StartAt < target.EndAt
                    && session.EndAt > target.StartAt,
                cancellationToken);

    private async Task<Member?> ResolveMemberAsync(BookingActor actor, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return null;
        }

        return await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(member => member.UserId == actor.UserId, cancellationToken);
    }

    private async Task<bool> OwnsMemberAsync(
        Guid memberId,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return false;
        }

        return await db.Members.AnyAsync(
            member => member.MemberId == memberId && member.UserId == actorUserId,
            cancellationToken);
    }

    private async Task<bool> IsAssignedCoachAsync(
        Guid sessionId,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return false;
        }

        var employee = await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == actorUserId, cancellationToken);

        if (employee is null)
        {
            return false;
        }

        return await db.ClassCoaches.AnyAsync(
            assignment => assignment.SessionId == sessionId
                && assignment.CoachId == employee.EmployeeId
                && assignment.EndedAt == null,
            cancellationToken);
    }

    private IQueryable<BookingResponse> BookingsWithDetails()
        => from booking in db.Bookings.AsNoTracking()
           join session in db.ClassSessions on booking.SessionId equals session.SessionId
           join sportClass in db.Classes on session.ClassId equals sportClass.ClassId
           join sport in db.Activities on sportClass.SportId equals sport.ActivityId
           join member in db.Members on booking.MemberId equals member.MemberId
           select new BookingResponse
           {
               BookingId = booking.BookingId,
               BookingNumber = booking.BookingNumber,
               SessionId = booking.SessionId,
               ClassId = sportClass.ClassId,
               ClassNumber = sportClass.ClassNumber,
               ClassName = sportClass.ClassName,
               SportName = sport.Name,
               MemberId = booking.MemberId,
               MemberName = member.FullName,
               MembershipId = booking.MembershipId,
               StartAt = session.StartAt,
               EndAt = session.EndAt,
               Location = session.Location,
               SessionStatus = session.Status,
               Status = booking.Status,
               BookedAt = booking.BookedAt,
               CancelledAt = booking.CancelledAt,
               CancelledBy = booking.CancelledBy,
               CancellationReason = booking.CancellationReason,
           };

    private async Task<BookingResponse?> ToResponseAsync(Guid bookingId, CancellationToken cancellationToken)
        => await BookingsWithDetails()
            .FirstOrDefaultAsync(booking => booking.BookingId == bookingId, cancellationToken);

    private static async Task<BookingListResult> ToPageAsync(
        IQueryable<BookingResponse> bookings,
        BookingQuery query,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = ScheduleRules.NormalizeStatus(query.Status);
            bookings = bookings.Where(booking => booking.Status == status);
        }

        if (query.From is { } from)
        {
            var fromUtc = from.UtcDateTime;
            bookings = bookings.Where(booking => booking.StartAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.UtcDateTime;
            bookings = bookings.Where(booking => booking.StartAt < toUtc);
        }

        var totalCount = await bookings.CountAsync(cancellationToken);
        var items = await bookings
            .OrderByDescending(booking => booking.StartAt)
            .ThenByDescending(booking => booking.BookedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return BookingListResult.Success(new BookingPageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        });
    }

    private sealed record MembershipChoice(Guid? MembershipId, BookingResult? Failure)
    {
        public static MembershipChoice Rejected(string errorCode, string detail)
            => new(null, BookingResult.Failure(errorCode, detail));
    }
}
