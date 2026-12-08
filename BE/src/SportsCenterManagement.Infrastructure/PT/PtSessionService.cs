using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Attendance;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.PT;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Credits;
using SportsCenterManagement.Infrastructure.Memberships;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;
using SportsCenterManagement.Infrastructure.Settings;

namespace SportsCenterManagement.Infrastructure.PT;

public sealed class PtSessionService(
    SportsCenterDbContext db,
    AuditWriter auditWriter,
    NotificationPublisher notifications) : IPtSessionService
{
    private const int DefaultDurationMinutes = 60;
    private const int MinDurationMinutes = 15;
    private const int MaxDurationMinutes = 240;
    private const int DefaultCancelBeforeHours = 24;
    private const string NoShowConsumesCreditPolicy = "ptNoShowConsumesCredit";

    public async Task<PtSessionResult> CreateAsync(
        CreatePTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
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
            cancellationToken,
            startAt);

        var membership = access.Membership;
        if (membership is null)
        {
            return PtSessionResult.Failure(access.ErrorCode!, access.Detail!);
        }

        var benefit = MembershipAccess.FindBenefit(
            MembershipAccess.Benefits(membership),
            MembershipUsage.PersonalTrainingBenefit);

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

        var ptMessage = $"PT session {session.PTNumber} on {CentreTime.LocalDate(session.StartAt):yyyy-MM-dd} is confirmed.";
        await notifications.TryPublishAsync(
            member.UserId,
            NotificationTypes.PtSessionConfirmed,
            "PT session confirmed",
            ptMessage,
            "PTSession",
            session.PTSessionId,
            cancellationToken);

        await notifications.TryPublishAsync(
            coach.UserId,
            NotificationTypes.PtSessionConfirmed,
            "PT session confirmed",
            ptMessage,
            "PTSession",
            session.PTSessionId,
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
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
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

        var memberUserId = await db.Members
            .AsNoTracking()
            .Where(item => item.MemberId == session.MemberId)
            .Select(item => item.UserId)
            .FirstOrDefaultAsync(cancellationToken);

        var coachUserId = await db.Employees
            .AsNoTracking()
            .Where(item => item.EmployeeId == session.CoachId)
            .Select(item => item.UserId)
            .FirstOrDefaultAsync(cancellationToken);

        var cancelledMessage = $"PT session {session.PTNumber} on {CentreTime.LocalDate(session.StartAt):yyyy-MM-dd} was cancelled.";
        await notifications.TryPublishAsync(
            memberUserId,
            NotificationTypes.PtSessionCancelled,
            "PT session cancelled",
            cancelledMessage,
            "PTSession",
            session.PTSessionId,
            cancellationToken);

        await notifications.TryPublishAsync(
            coachUserId,
            NotificationTypes.PtSessionCancelled,
            "PT session cancelled",
            cancelledMessage,
            "PTSession",
            session.PTSessionId,
            cancellationToken);

        return PtSessionResult.Success(response!);
    }

    /// <summary>
    /// PT-004. The attendance row and the credit ledger entry are written in the same save as
    /// the status change, so a completed session cannot exist without its result, and a second
    /// completion finds the session already `Completed` instead of consuming the credit again.
    /// </summary>
    public async Task<PtSessionResult> CompleteAsync(
        Guid ptSessionId,
        CompletePTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var (loadedSession, failure) = await LoadMarkableSessionAsync(
            ptSessionId,
            actor,
            "Only the assigned coach or staff can complete this PT session.",
            cancellationToken);

        if (failure is not null)
        {
            return failure;
        }

        var session = loadedSession!;
        var now = DateTime.UtcNow;
        if (!ScheduleRules.HasStarted(session.StartAt, now))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.NotStarted,
                "The PT session cannot be completed before it starts.");
        }

        var status = AttendanceStatus.Normalize(request.Status ?? AttendanceStatus.Present);
        if (status is null
            || status is AttendanceStatus.Absent or AttendanceStatus.Excused or AttendanceStatus.NoShow)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.ValidationError,
                "Completion records Present or Late; a missed session is recorded through the no-show flow.");
        }

        if (request.CheckOutAt is not null
            && (request.CheckInAt is null || request.CheckOutAt < request.CheckInAt))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.ValidationError,
                "CheckOutAt requires CheckInAt and cannot be earlier.");
        }

        var notes = ScheduleRules.Trim(request.Notes);
        if (notes is { Length: > 500 })
        {
            return PtSessionResult.Failure(
                PtErrorCodes.ValidationError,
                "Notes cannot be longer than 500 characters.");
        }

        if (await TryConsumePtCreditAsync(
                session,
                now,
                actor.UserId,
                "PT session completed.",
                cancellationToken) is { } creditFailure)
        {
            return creditFailure;
        }

        var before = await ToResponseAsync(ptSessionId, cancellationToken);

        db.Attendances.Add(new Attendance
        {
            AttendanceId = Guid.NewGuid(),
            MemberId = session.MemberId,
            PTSessionId = session.PTSessionId,
            Status = status,
            CheckInAt = request.CheckInAt?.UtcDateTime,
            CheckOutAt = request.CheckOutAt?.UtcDateTime,
            RecordedBy = actor.UserId!,
            RecordedAt = now,
            Notes = notes,
            IsLocked = false,
        });

        session.Status = ScheduleRules.Completed;

        if (await TrySaveMarkAsync(cancellationToken) is { } saveFailure)
        {
            return saveFailure;
        }

        var response = await ToResponseAsync(ptSessionId, cancellationToken);
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "CompletePTSession",
            "PTSession",
            ptSessionId,
            "PT session completed.",
            ipAddress,
            JsonSerializer.Serialize(before),
            JsonSerializer.Serialize(response),
            cancellationToken);

        return PtSessionResult.Success(response!);
    }

    /// <summary>
    /// PT-005. A member who does not turn up is marked `NoShow` by the assigned coach or staff;
    /// the same attendance row and the same credit ledger used by PT-004 are reused, so a
    /// session is never charged twice and the ledger stays the single source of truth.
    /// </summary>
    public async Task<PtSessionResult> MarkNoShowAsync(
        Guid ptSessionId,
        NoShowPTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var (loadedSession, failure) = await LoadMarkableSessionAsync(
            ptSessionId,
            actor,
            "Only the assigned coach or staff can mark this PT session as a no-show.",
            cancellationToken);

        if (failure is not null)
        {
            return failure;
        }

        var session = loadedSession!;
        var now = DateTime.UtcNow;

        if (!ScheduleRules.HasStarted(session.StartAt, now))
        {
            return PtSessionResult.Failure(
                PtErrorCodes.NotStarted,
                "A no-show can only be recorded once the session has started.");
        }

        var reason = ScheduleRules.Trim(request.Reason);
        if (reason is { Length: > 500 })
        {
            return PtSessionResult.Failure(
                PtErrorCodes.ValidationError,
                "Reason cannot be longer than 500 characters.");
        }

        // The centre decides whether a missed session still costs a credit; the caller can
        // never pass an amount, so a coach cannot adjust a balance by hand.
        if (await PolicySettings.BoolAsync(db, NoShowConsumesCreditPolicy, true, cancellationToken)
            && await TryConsumePtCreditAsync(
                session,
                now,
                actor.UserId,
                "PT session no-show.",
                cancellationToken) is { } creditFailure)
        {
            return creditFailure;
        }

        var before = await ToResponseAsync(ptSessionId, cancellationToken);

        db.Attendances.Add(new Attendance
        {
            AttendanceId = Guid.NewGuid(),
            MemberId = session.MemberId,
            PTSessionId = session.PTSessionId,
            Status = AttendanceStatus.NoShow,
            RecordedBy = actor.UserId!,
            RecordedAt = now,
            Notes = reason,
            IsLocked = false,
        });

        session.Status = ScheduleRules.NoShow;

        if (await TrySaveMarkAsync(cancellationToken) is { } saveFailure)
        {
            return saveFailure;
        }

        var response = await ToResponseAsync(ptSessionId, cancellationToken);
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "MarkPTSessionNoShow",
            "PTSession",
            ptSessionId,
            reason ?? "PT session marked as a no-show.",
            ipAddress,
            JsonSerializer.Serialize(before),
            JsonSerializer.Serialize(response),
            cancellationToken);

        return PtSessionResult.Success(response!);
    }

    /// <summary>
    /// The save shared by PT-004 and PT-005. A losing race is reported as
    /// `PT_SESSION_ALREADY_COMPLETED`, which is what the unique attendance and ledger indexes
    /// enforce underneath.
    /// </summary>
    private async Task<PtSessionResult?> TrySaveMarkAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();

            return PtSessionResult.Failure(
                PtErrorCodes.ConcurrencyConflict,
                "The PT session was changed by someone else. Reload it and try again.");
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();

            return PtSessionResult.Failure(
                PtErrorCodes.AlreadyCompleted,
                "The PT session was already marked by another request.");
        }
    }

    /// <summary>
    /// The checks shared by PT-004 and PT-005: the session exists, the caller is the assigned
    /// coach or staff, and the row is still open. Keeping them together means a new marking
    /// flow cannot forget one of them.
    /// </summary>
    private async Task<(PTSession? Session, PtSessionResult? Failure)> LoadMarkableSessionAsync(
        Guid ptSessionId,
        PtSessionActor actor,
        string forbiddenDetail,
        CancellationToken cancellationToken)
    {
        var session = await db.PTSessions
            .FirstOrDefaultAsync(item => item.PTSessionId == ptSessionId, cancellationToken);

        if (session is null)
        {
            return (null, PtSessionResult.Failure(
                PtErrorCodes.NotFound,
                "The PT session was not found."));
        }

        if (!actor.IsStaff && !await IsOwnCoachAsync(session.CoachId, actor.UserId, cancellationToken))
        {
            return (null, PtSessionResult.Failure(PtErrorCodes.Forbidden, forbiddenDetail));
        }

        if (session.Status == ScheduleRules.Cancelled)
        {
            return (null, PtSessionResult.Failure(
                PtErrorCodes.AlreadyCancelled,
                "A cancelled PT session cannot be marked."));
        }

        if (session.Status is ScheduleRules.Completed or ScheduleRules.NoShow)
        {
            return (null, PtSessionResult.Failure(
                PtErrorCodes.AlreadyCompleted,
                "The PT session is already completed or marked as a no-show."));
        }

        if (await db.Attendances.AnyAsync(
                item => item.PTSessionId == session.PTSessionId,
                cancellationToken))
        {
            return (null, PtSessionResult.Failure(
                PtErrorCodes.AlreadyCompleted,
                "The PT session already has an attendance record."));
        }

        return (session, null);
    }

    /// <summary>
    /// Writes the single `Consume` row of the 19.8 ledger for a limited PT benefit. An
    /// unlimited benefit has nothing to draw down, so it writes no row at all.
    /// </summary>
    private async Task<PtSessionResult?> TryConsumePtCreditAsync(
        PTSession session,
        DateTime now,
        string? actorUserId,
        string reason,
        CancellationToken cancellationToken)
    {
        var membership = await db.Memberships
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MembershipId == session.MembershipId, cancellationToken);

        if (membership is null)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.MembershipNotFound,
                "The membership for this PT session was not found.");
        }

        var benefit = MembershipAccess.FindBenefit(
            MembershipAccess.Benefits(membership),
            MembershipUsage.PersonalTrainingBenefit);

        if (benefit is null)
        {
            return PtSessionResult.Failure(
                PtErrorCodes.BenefitInvalid,
                "The membership no longer includes personal training.");
        }

        // The schema's unique effect index keeps Consume single-shot per source row.
        if (!benefit.IsUnlimited)
        {
            db.CreditHistory.Add(CreditLedger.Consumed(
                session.MembershipId,
                session.MemberId,
                CreditLedger.PtCredit,
                CreditLedger.PTSessionSource,
                session.PTSessionId,
                reason,
                now,
                actorUserId));
        }

        return null;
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
        => allowance > 0
            && await MembershipUsage.CommittedAsync(
                db,
                membershipId,
                MembershipUsage.PersonalTrainingBenefit,
                cancellationToken) < allowance;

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
           join attendance in db.Attendances on session.PTSessionId equals attendance.PTSessionId into marks
           from mark in marks.DefaultIfEmpty()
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
               AttendanceId = mark == null ? null : mark.AttendanceId,
               AttendanceStatus = mark == null ? null : mark.Status,
               AttendanceRecordedBy = mark == null ? null : mark.RecordedBy,
               AttendanceRecordedAt = mark == null ? null : mark.RecordedAt,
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
