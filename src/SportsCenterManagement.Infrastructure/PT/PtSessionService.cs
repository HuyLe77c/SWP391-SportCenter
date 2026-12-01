using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.PT;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Memberships;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;
using SportsCenterManagement.Infrastructure.Settings;

namespace SportsCenterManagement.Infrastructure.PT;

public sealed class PtSessionService(SportsCenterDbContext db, AuditWriter auditWriter) : IPtSessionService
{
    private const string PersonalTrainingBenefit = "PersonalTraining";
    private const int DefaultDurationMinutes = 60;
    private const int MinDurationMinutes = 15;
    private const int MaxDurationMinutes = 240;
    private const int DefaultCancelBeforeHours = 24;

    public async Task<PtSessionResult> CreateAsync(
        CreatePTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var member = await ResolveMemberAsync(actor, cancellationToken);
        if (member is null)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.Forbidden,
                "The signed-in account is not linked to a member profile.");
        }

        if (member.Status != "Active")
        {
            return PtSessionResult.Failure(
                PtErrorCodes.MemberBlocked,
                $"A member with status {member.Status} cannot book a PT session.");
        }

        var coach = await db.Employees
            .FirstOrDefaultAsync(item => item.EmployeeId == request.CoachId, cancellationToken);

        if (coach is null)
        {
            return PtSessionResult.Failure(PtErrorCodes.CoachNotFound, "The coach was not found.");
        }

        if (await CoachAvailability.UnavailableReasonAsync(db, coach, cancellationToken) is { } unavailable)
        {
            return PtSessionResult.Failure(PtErrorCodes.CoachNotAvailable, unavailable);
        }

        var startAt = request.StartAt.UtcDateTime;
        if (startAt <= now)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.InPast,
                "A PT session has to start in the future.");
        }

        var duration = request.DurationMinutes ?? DefaultDurationMinutes;
        if (duration is < MinDurationMinutes or > MaxDurationMinutes)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.ValidationError,
                $"DurationMinutes must be between {MinDurationMinutes} and {MaxDurationMinutes}.");
        }

        var endAt = startAt.AddMinutes(duration);

        // The availability endpoint only offers slots inside the opening window, so a
        // booking outside it must be refused instead of silently accepted.
        if (!CentreTime.IsWithinWindow(startAt, endAt))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.SlotUnavailable,
                $"PT sessions run between {CentreTime.OperatingStartHour:D2}:00 and {CentreTime.OperatingEndHour:D2}:00 Asia/Ho_Chi_Minh.");
        }

        var access = await MembershipAccess.ResolveAsync(
            db,
            member.MemberId,
            request.MembershipId,
            now,
            cancellationToken);

        var membership = access.Membership;
        if (membership is null)
        {
            return PtSessionResult.Failure(access.ErrorCode!, access.Detail!);
        }

        var benefit = MembershipAccess.FindBenefit(
            MembershipAccess.Benefits(membership),
            PersonalTrainingBenefit);

        if (benefit is null)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.BenefitInvalid,
                "The membership does not include personal training.");
        }

        if (!benefit.IsUnlimited
            && !await HasPtAllowanceAsync(membership.MembershipId, benefit.Value ?? 0, cancellationToken))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.InsufficientCredit,
                "The membership has no remaining personal-training sessions.");
        }

        if (await HasMemberConflictAsync(member.MemberId, startAt, endAt, cancellationToken))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.TimeConflict,
                "The member already has a class booking or PT session that overlaps this slot.");
        }

        if (await CoachAvailability.HasConflictAsync(db, coach.EmployeeId, startAt, endAt, null, cancellationToken))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.CoachTimeConflict,
                "The coach is teaching a class or training another member in this slot.");
        }

        var session = new PTSession
        {
            PTSessionId = Guid.NewGuid(),
            PTNumber = ScheduleRules.CreateCode("PT", true),
            MemberId = member.MemberId,
            CoachId = coach.EmployeeId,
            MembershipId = membership.MembershipId,
            StartAt = startAt,
            EndAt = endAt,
            // The approved schema has no "Requested" state and seeds ptAutoConfirm = true,
            // so a booking is confirmed as soon as it is accepted.
            Status = ScheduleRules.Confirmed,
            BookedAt = now,
            Location = ScheduleRules.Trim(request.Location),
            Notes = ScheduleRules.Trim(request.Notes),
            CreatedAt = now,
        };

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        // Re-checked inside the transaction: the coach may have been booked between the
        // first check and this insert.
        if (await CoachAvailability.HasConflictAsync(
                db,
                coach.EmployeeId,
                startAt,
                endAt,
                null,
                cancellationToken))
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            return PtSessionResult.Failure(
                PtErrorCodes.CoachTimeConflict,
                "The coach was booked in this slot by another request.");
        }

        if (await HasMemberConflictAsync(member.MemberId, startAt, endAt, cancellationToken))
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            return PtSessionResult.Failure(
                PtErrorCodes.TimeConflict,
                "The member was booked in this slot by another request.");
        }

        db.PTSessions.Add(session);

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

            db.Entry(session).State = EntityState.Detached;

            return PtSessionResult.Failure(
                PtErrorCodes.CoachTimeConflict,
                "The slot could not be saved because it was taken by another request.");
        }

        var response = await ToResponseAsync(session.PTSessionId, cancellationToken);
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "CreatePTSession",
            "PTSession",
            session.PTSessionId,
            "PT session booked.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return PtSessionResult.Success(response!);
    }

    public async Task<PtAvailabilityResult> GetAvailabilityAsync(
        Guid coachId,
        DateOnly onDate,
        int? durationMinutes,
        CancellationToken cancellationToken = default)
    {
        var coach = await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.EmployeeId == coachId, cancellationToken);

        if (coach is null)
        {
            return PtAvailabilityResult.Failure(
                PtErrorCodes.CoachNotFound,
                "The coach was not found.");
        }

        if (await CoachAvailability.UnavailableReasonAsync(db, coach, cancellationToken) is { } unavailable)
        {
            return PtAvailabilityResult.Failure(PtErrorCodes.CoachNotAvailable, unavailable);
        }

        var duration = durationMinutes ?? DefaultDurationMinutes;
        if (duration is < MinDurationMinutes or > MaxDurationMinutes)
        {
            return PtAvailabilityResult.Failure(
                PtErrorCodes.ValidationError,
                $"DurationMinutes must be between {MinDurationMinutes} and {MaxDurationMinutes}.");
        }

        var windowStart = CentreTime.WindowStartUtc(onDate);
        var windowEnd = CentreTime.WindowEndUtc(onDate);

        var classBusy = await db.ClassCoaches
            .Where(assignment => assignment.CoachId == coachId && assignment.EndedAt == null)
            .Join(
                db.ClassSessions,
                assignment => assignment.SessionId,
                session => session.SessionId,
                (assignment, session) => session)
            .Where(session => session.Status != ScheduleRules.Cancelled
                && session.StartAt < windowEnd
                && session.EndAt > windowStart)
            .Select(session => new { session.StartAt, session.EndAt })
            .ToListAsync(cancellationToken);

        var ptBusy = await db.PTSessions
            .Where(session => session.CoachId == coachId
                && (session.Status == ScheduleRules.Confirmed
                    || session.Status == ScheduleRules.InProgress)
                && session.StartAt < windowEnd
                && session.EndAt > windowStart)
            .Select(session => new { session.StartAt, session.EndAt })
            .ToListAsync(cancellationToken);

        var busy = classBusy
            .Select(item => (item.StartAt, item.EndAt))
            .Concat(ptBusy.Select(item => (item.StartAt, item.EndAt)))
            .ToList();

        var now = DateTime.UtcNow;
        var slots = new List<PtSlotResponse>();

        for (var start = windowStart; start.AddMinutes(duration) <= windowEnd; start = start.AddMinutes(duration))
        {
            var end = start.AddMinutes(duration);
            var isBusy = busy.Any(item => item.StartAt < end && item.EndAt > start);

            slots.Add(new PtSlotResponse
            {
                StartAt = start,
                EndAt = end,
                IsAvailable = !isBusy && start > now,
            });
        }

        return PtAvailabilityResult.Success(new PtAvailabilityResponse
        {
            CoachId = coach.EmployeeId,
            CoachName = coach.FullName,
            Date = onDate,
            UtcOffsetMinutes = (int)CentreTime.Offset.TotalMinutes,
            DurationMinutes = duration,
            Slots = slots,
        });
    }

    public async Task<PtSessionResult> CancelAsync(
        Guid ptSessionId,
        CancelPTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var session = await db.PTSessions
            .FirstOrDefaultAsync(item => item.PTSessionId == ptSessionId, cancellationToken);

        if (session is null)
        {
            return PtSessionResult.Failure(PtErrorCodes.NotFound, "The PT session was not found.");
        }

        var isOwner = !actor.IsStaff
            && await OwnsMemberAsync(session.MemberId, actor.UserId, cancellationToken);

        if (!actor.IsStaff
            && !isOwner
            && !await IsOwnCoachAsync(session.CoachId, actor.UserId, cancellationToken))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.Forbidden,
                "Only the member, the assigned coach or staff can cancel this PT session.");
        }

        if (session.Status == ScheduleRules.Cancelled)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.AlreadyCancelled,
                "The PT session is already cancelled.");
        }

        if (session.Status is ScheduleRules.Completed or ScheduleRules.NoShow)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.AlreadyCompleted,
                "A completed or missed PT session cannot be cancelled.");
        }

        if (session.Status == ScheduleRules.InProgress)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.Started,
                "The PT session already started and cannot be cancelled.");
        }

        var now = DateTime.UtcNow;
        var reason = ScheduleRules.Trim(request.Reason);

        if (ScheduleRules.HasStarted(session.StartAt, now))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.Started,
                "The PT session already started and cannot be cancelled.");
        }

        // The specification requires a recorded reason when the centre or the coach
        // cancels; a member may simply cancel their own booking.
        if (!isOwner && string.IsNullOrWhiteSpace(reason))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.ValidationError,
                "A reason is required when staff or the coach cancels a PT session.");
        }

        reason ??= isOwner ? "Cancelled by the member." : "Cancelled by the coach.";

        if (!actor.IsStaff)
        {
            var deadline = await PolicySettings.IntAsync(
                db,
                "ptCancelBeforeHours",
                DefaultCancelBeforeHours,
                cancellationToken);

            if (session.StartAt - now < TimeSpan.FromHours(deadline))
            {
                return PtSessionResult.Failure(
                    PtErrorCodes.CancellationExpired,
                    $"A member or coach can only cancel at least {deadline} hour(s) before the session.");
            }
        }

        var before = await ToResponseAsync(ptSessionId, cancellationToken);

        session.Status = ScheduleRules.Cancelled;
        session.CancelledAt = now;
        session.CancelledBy = actor.UserId;
        session.CancellationReason = reason;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.ConcurrencyConflict,
                "The PT session was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(ptSessionId, cancellationToken);
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "CancelPTSession",
            "PTSession",
            session.PTSessionId,
            reason,
            ipAddress,
            JsonSerializer.Serialize(before),
            JsonSerializer.Serialize(response),
            cancellationToken);

        return PtSessionResult.Success(response!);
    }

    public async Task<PtSessionListResult> ListMineAsync(
        PtSessionQuery query,
        PtSessionActor actor,
        CancellationToken cancellationToken = default)
    {
        var member = await ResolveMemberAsync(actor, cancellationToken);
        if (member is null)
        {
            return PtSessionListResult.Failure(
                PtErrorCodes.Forbidden,
                "The signed-in account is not linked to a member profile.");
        }

        var sessions = PtSessionsWithDetails().Where(session => session.MemberId == member.MemberId);
        return await ToPageAsync(sessions, query, cancellationToken);
    }

    public async Task<PtSessionResult> GetAsync(
        Guid ptSessionId,
        PtSessionActor actor,
        CancellationToken cancellationToken = default)
    {
        var session = await PtSessionsWithDetails()
            .FirstOrDefaultAsync(item => item.PTSessionId == ptSessionId, cancellationToken);

        if (session is null)
        {
            return PtSessionResult.Failure(PtErrorCodes.NotFound, "The PT session was not found.");
        }

        if (!actor.IsStaff
            && !await OwnsMemberAsync(session.MemberId, actor.UserId, cancellationToken)
            && !await IsOwnCoachAsync(session.CoachId, actor.UserId, cancellationToken))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.Forbidden,
                "Only the member, the assigned coach or staff can read this PT session.");
        }

        return PtSessionResult.Success(session);
    }

    /// <summary>
    /// A limited PT benefit is measured against the sessions already committed on that
    /// membership. This is derived from the PT rows on purpose: the append-only credit
    /// ledger of the specification (12.7) takes over when attendance is implemented.
    /// </summary>
    private async Task<bool> HasPtAllowanceAsync(
        Guid membershipId,
        int allowance,
        CancellationToken cancellationToken)
    {
        if (allowance <= 0)
        {
            return false;
        }

        var committed = await db.PTSessions.CountAsync(
            session => session.MembershipId == membershipId
                && session.Status != ScheduleRules.Cancelled,
            cancellationToken);

        return committed < allowance;
    }

    private async Task<bool> HasMemberConflictAsync(
        Guid memberId,
        DateTime startAt,
        DateTime endAt,
        CancellationToken cancellationToken)
    {
        var ptConflict = await db.PTSessions.AnyAsync(
            session => session.MemberId == memberId
                && (session.Status == ScheduleRules.Confirmed
                    || session.Status == ScheduleRules.InProgress)
                && session.StartAt < endAt
                && session.EndAt > startAt,
            cancellationToken);

        if (ptConflict)
        {
            return true;
        }

        return await db.Bookings
            .Where(booking => booking.MemberId == memberId && booking.Status == ScheduleRules.Confirmed)
            .Join(
                db.ClassSessions,
                booking => booking.SessionId,
                session => session.SessionId,
                (booking, session) => session)
            .AnyAsync(
                session => session.Status != ScheduleRules.Cancelled
                    && session.StartAt < endAt
                    && session.EndAt > startAt,
                cancellationToken);
    }

    private async Task<Member?> ResolveMemberAsync(
        PtSessionActor actor,
        CancellationToken cancellationToken)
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

    private async Task<bool> IsOwnCoachAsync(
        Guid coachId,
        string? actorUserId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return false;
        }

        return await db.Employees.AnyAsync(
            employee => employee.EmployeeId == coachId && employee.UserId == actorUserId,
            cancellationToken);
    }

    private IQueryable<PtSessionResponse> PtSessionsWithDetails()
        => from session in db.PTSessions.AsNoTracking()
           join member in db.Members on session.MemberId equals member.MemberId
           join coach in db.Employees on session.CoachId equals coach.EmployeeId
           select new PtSessionResponse
           {
               PTSessionId = session.PTSessionId,
               PTNumber = session.PTNumber,
               MemberId = session.MemberId,
               MemberName = member.FullName,
               CoachId = session.CoachId,
               CoachName = coach.FullName,
               CoachEmployeeNumber = coach.EmployeeNumber,
               MembershipId = session.MembershipId,
               StartAt = session.StartAt,
               EndAt = session.EndAt,
               Status = session.Status,
               BookedAt = session.BookedAt,
               Location = session.Location,
               Notes = session.Notes,
               CancelledAt = session.CancelledAt,
               CancellationReason = session.CancellationReason,
           };

    private async Task<PtSessionResponse?> ToResponseAsync(
        Guid ptSessionId,
        CancellationToken cancellationToken)
        => await PtSessionsWithDetails()
            .FirstOrDefaultAsync(item => item.PTSessionId == ptSessionId, cancellationToken);

    private static async Task<PtSessionListResult> ToPageAsync(
        IQueryable<PtSessionResponse> sessions,
        PtSessionQuery query,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = ScheduleRules.NormalizeStatus(query.Status);
            sessions = sessions.Where(session => session.Status == status);
        }

        if (query.From is { } from)
        {
            var fromUtc = from.UtcDateTime;
            sessions = sessions.Where(session => session.StartAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.UtcDateTime;
            sessions = sessions.Where(session => session.StartAt < toUtc);
        }

        var totalCount = await sessions.CountAsync(cancellationToken);
        var items = await sessions
            .OrderByDescending(session => session.StartAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return PtSessionListResult.Success(new PtSessionPageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        });
    }
}
