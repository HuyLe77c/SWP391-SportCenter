using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Attendance;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Attendances;

public sealed class AttendanceService(SportsCenterDbContext db, AuditWriter auditWriter) : IAttendanceService
{
    private const int NotesMaxLength = 500;
    private const int ReasonMaxLength = 500;

    public async Task<MemberAttendancePageResponse> GetMyHistoryAsync(
        string? userId,
        MemberAttendanceQuery query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return EmptyMemberPage(query);
        }

        var memberId = await db.Members
            .AsNoTracking()
            .Where(member => member.UserId == userId)
            .Select(member => (Guid?)member.MemberId)
            .FirstOrDefaultAsync(cancellationToken);

        if (memberId is null)
        {
            return EmptyMemberPage(query);
        }

        var rows = await db.Attendances
            .AsNoTracking()
            .Where(attendance => attendance.MemberId == memberId.Value)
            .ToListAsync(cancellationToken);

        var bookingIds = rows
            .Where(row => row.BookingId.HasValue)
            .Select(row => row.BookingId!.Value)
            .Distinct()
            .ToList();

        var bookings = bookingIds.Count == 0
            ? new Dictionary<Guid, Booking>()
            : await db.Bookings
                .AsNoTracking()
                .Where(booking => bookingIds.Contains(booking.BookingId))
                .ToDictionaryAsync(booking => booking.BookingId, cancellationToken);

        var sessionIds = bookings.Values.Select(booking => booking.SessionId).Distinct().ToList();
        var sessions = sessionIds.Count == 0
            ? new Dictionary<Guid, ClassSession>()
            : await db.ClassSessions
                .AsNoTracking()
                .Where(session => sessionIds.Contains(session.SessionId))
                .ToDictionaryAsync(session => session.SessionId, cancellationToken);

        var classIds = sessions.Values.Select(session => session.ClassId).Distinct().ToList();
        var classes = classIds.Count == 0
            ? new Dictionary<Guid, SportClass>()
            : await db.Classes
                .AsNoTracking()
                .Where(item => classIds.Contains(item.ClassId))
                .ToDictionaryAsync(item => item.ClassId, cancellationToken);

        var ptIds = rows
            .Where(row => row.PTSessionId.HasValue)
            .Select(row => row.PTSessionId!.Value)
            .Distinct()
            .ToList();

        var ptSessions = ptIds.Count == 0
            ? new Dictionary<Guid, PTSession>()
            : await db.PTSessions
                .AsNoTracking()
                .Where(session => ptIds.Contains(session.PTSessionId))
                .ToDictionaryAsync(session => session.PTSessionId, cancellationToken);

        var items = rows.Select(row =>
        {
            Booking? booking = null;
            if (row.BookingId is { } bookingId)
            {
                bookings.TryGetValue(bookingId, out booking);
            }

            ClassSession? session = null;
            if (booking is not null)
            {
                sessions.TryGetValue(booking.SessionId, out session);
            }

            SportClass? sportClass = null;
            if (session is not null)
            {
                classes.TryGetValue(session.ClassId, out sportClass);
            }

            PTSession? ptSession = null;
            if (row.PTSessionId is { } ptSessionId)
            {
                ptSessions.TryGetValue(ptSessionId, out ptSession);
            }

            return new MemberAttendanceResponse
            {
                AttendanceId = row.AttendanceId,
                SessionId = session?.SessionId,
                PTSessionId = ptSession?.PTSessionId,
                BookingNumber = booking?.BookingNumber,
                Title = sportClass?.ClassName ?? "Buổi tập cá nhân (PT)",
                Location = session?.Location ?? ptSession?.Location,
                StartAt = session?.StartAt ?? ptSession?.StartAt,
                EndAt = session?.EndAt ?? ptSession?.EndAt,
                Status = row.Status,
                CheckInAt = row.CheckInAt,
                CheckOutAt = row.CheckOutAt,
                Notes = row.Notes,
                RecordedAt = row.RecordedAt,
                IsLocked = row.IsLocked,
            };
        })
        .ToList();

        if (query.From is { } from)
        {
            items = items
                .Where(item => item.StartAt is null || DateOnly.FromDateTime(item.StartAt.Value) >= from)
                .ToList();
        }

        if (query.To is { } to)
        {
            items = items
                .Where(item => item.StartAt is null || DateOnly.FromDateTime(item.StartAt.Value) <= to)
                .ToList();
        }

        var ordered = items
            .OrderByDescending(item => item.StartAt ?? item.RecordedAt)
            .ToList();

        var totalCount = ordered.Count;
        var pageItems = ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        return new MemberAttendancePageResponse
        {
            Items = pageItems,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    private static MemberAttendancePageResponse EmptyMemberPage(MemberAttendanceQuery query) => new()
    {
        Items = [],
        Page = query.Page,
        PageSize = query.PageSize,
        TotalCount = 0,
        TotalPages = 0,
    };

    public async Task<AttendanceSessionResult> GetForSessionAsync(
        Guid sessionId,
        AttendanceActor actor,
        CancellationToken cancellationToken = default)
    {
        var session = await db.ClassSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.SessionNotFound,
                "The class session was not found.");
        }

        if (!await CanRecordAsync(sessionId, actor, cancellationToken))
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.Forbidden,
                "Only staff or the coach assigned to the session can read its attendance.");
        }

        return AttendanceSessionResult.Success(await BuildRosterAsync(session, cancellationToken));
    }

    public async Task<AttendanceSessionResult> RecordAsync(
        Guid sessionId,
        RecordAttendanceRequest request,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.SessionNotFound,
                "The class session was not found.");
        }

        if (!await CanRecordAsync(sessionId, actor, cancellationToken))
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.Forbidden,
                "Only staff or the coach assigned to the session can record its attendance.");
        }

        if (session.Status == ScheduleRules.Cancelled)
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.SessionCancelled,
                "The class session was cancelled.");
        }

        if (session.AttendanceLockedAt is not null)
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.Locked,
                "Attendance for this session is locked.");
        }

        var now = DateTime.UtcNow;
        if (!ScheduleRules.HasStarted(session.StartAt, now))
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.SessionClosed,
                "Attendance cannot be recorded before the session starts.");
        }

        if (ValidationError(request, out var validationDetail) is { } validation)
        {
            return AttendanceSessionResult.Failure(validation, validationDetail!);
        }

        var attendances = new List<Attendance>();

        foreach (var entry in request.Entries)
        {
            var booking = await db.Bookings
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.BookingId == entry.BookingId && item.SessionId == sessionId,
                    cancellationToken);

            if (booking is null)
            {
                return AttendanceSessionResult.Failure(
                    AttendanceErrorCodes.BookingNotFound,
                    "The booking does not belong to this session.");
            }

            if (booking.Status != ScheduleRules.Confirmed)
            {
                return AttendanceSessionResult.Failure(
                    AttendanceErrorCodes.BookingCancelled,
                    "A cancelled booking cannot be marked as attended.");
            }

            var alreadyRecorded = await db.Attendances.AnyAsync(
                item => item.BookingId == booking.BookingId,
                cancellationToken);

            if (alreadyRecorded)
            {
                return AttendanceSessionResult.Failure(
                    AttendanceErrorCodes.Duplicate,
                    "Attendance was already recorded for this booking.");
            }

            attendances.Add(new Attendance
            {
                AttendanceId = Guid.NewGuid(),
                MemberId = booking.MemberId,
                BookingId = booking.BookingId,
                Status = AttendanceStatus.Normalize(entry.Status)!,
                CheckInAt = entry.CheckInAt?.UtcDateTime,
                CheckOutAt = entry.CheckOutAt?.UtcDateTime,
                RecordedBy = actor.UserId!,
                RecordedAt = now,
                Notes = ScheduleRules.Trim(entry.Notes),
                IsLocked = false,
            });
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        db.Attendances.AddRange(attendances);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.ConcurrencyConflict,
                "The session was changed by someone else. Reload it and try again.");
        }
        catch (DbUpdateException)
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            foreach (var attendance in attendances)
            {
                db.Entry(attendance).State = EntityState.Detached;
            }

            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.Duplicate,
                "Attendance was already recorded for one of these bookings.");
        }

        var roster = await BuildRosterAsync(session, cancellationToken);
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "RecordAttendance",
            "ClassSession",
            session.SessionId,
            $"Recorded {attendances.Count} attendance row(s).",
            ipAddress,
            null,
            JsonSerializer.Serialize(roster),
            cancellationToken);

        return AttendanceSessionResult.Success(roster);
    }

    /// <summary>
    /// ATT-002. Only the status, times and notes can change; RecordedBy and RecordedAt stay
    /// with whoever recorded the row, so a caller cannot claim someone else's work.
    /// </summary>
    public async Task<AttendanceResult> UpdateAsync(
        Guid attendanceId,
        UpdateAttendanceRequest request,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var attendance = await db.Attendances
            .FirstOrDefaultAsync(item => item.AttendanceId == attendanceId, cancellationToken);

        // PT rows carry PTSessionId instead of BookingId + SessionId.
        if (attendance?.PTSessionId is { } ptSessionId)
        {
            var ptSession = await db.PTSessions
                .FirstOrDefaultAsync(item => item.PTSessionId == ptSessionId, cancellationToken);

            if (ptSession is null)
            {
                return AttendanceResult.Failure(
                    AttendanceErrorCodes.PtSessionNotFound,
                    "The PT session was not found.");
            }

            if (!await IsPtCoachAsync(ptSession.CoachId, actor, cancellationToken))
            {
                return AttendanceResult.Failure(
                    AttendanceErrorCodes.Forbidden,
                    "Only staff or the coach assigned to the PT session can edit its attendance.");
            }

            if (attendance.IsLocked)
            {
                return AttendanceResult.Failure(
                    AttendanceErrorCodes.Locked,
                    "Attendance for this PT session is locked.");
            }

            if (EntryValidationError(
                    request.Status,
                    request.CheckInAt,
                    request.CheckOutAt,
                    request.Notes,
                    out var ptValidationDetail) is { } ptValidation)
            {
                return AttendanceResult.Failure(ptValidation, ptValidationDetail!);
            }

            var ptReason = ScheduleRules.Trim(request.Reason);
            if (ptReason is null)
            {
                return AttendanceResult.Failure(
                    AttendanceErrorCodes.ValidationError,
                    "A reason is required when changing a recorded attendance.");
            }

            if (ptReason.Length > ReasonMaxLength)
            {
                return AttendanceResult.Failure(
                    AttendanceErrorCodes.ValidationError,
                    $"Reason cannot be longer than {ReasonMaxLength} characters.");
            }

            var ptBefore = JsonSerializer.Serialize(AttendanceSnapshot(attendance));

            attendance.Status = AttendanceStatus.Normalize(request.Status)!;
            attendance.CheckInAt = request.CheckInAt?.UtcDateTime;
            attendance.CheckOutAt = request.CheckOutAt?.UtcDateTime;
            attendance.Notes = ScheduleRules.Trim(request.Notes);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.Entry(attendance).State = EntityState.Detached;

                return AttendanceResult.Failure(
                    AttendanceErrorCodes.ConcurrencyConflict,
                    "The attendance was changed by someone else. Reload it and try again.");
            }

            var ptResponse = await BuildAttendanceAsync(attendance, ptSessionId, cancellationToken);
            await auditWriter.TryWriteAsync(
                actor.UserId,
                "UpdateAttendance",
                "Attendance",
                attendance.AttendanceId,
                ptReason,
                ipAddress,
                ptBefore,
                JsonSerializer.Serialize(ptResponse),
                cancellationToken);

            return AttendanceResult.Success(ptResponse);
        }

        var booking = attendance?.BookingId is { } bookingId
            ? await db.Bookings
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.BookingId == bookingId, cancellationToken)
            : null;

        var session = booking is null
            ? null
            : await db.ClassSessions
                .FirstOrDefaultAsync(item => item.SessionId == booking.SessionId, cancellationToken);

        if (attendance is null || booking is null || session is null)
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.NotFound,
                "The attendance record was not found for a class booking.");
        }

        if (!await CanRecordAsync(session.SessionId, actor, cancellationToken))
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.Forbidden,
                "Only staff or the coach assigned to the session can edit its attendance.");
        }

        // A session lock freezes the whole roster; a single locked row is honoured too so a
        // row can be frozen without locking every other member of the session.
        if (attendance.IsLocked || session.AttendanceLockedAt is not null)
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.Locked,
                "Attendance for this session is locked.");
        }

        if (EntryValidationError(
                request.Status,
                request.CheckInAt,
                request.CheckOutAt,
                request.Notes,
                out var validationDetail) is { } validation)
        {
            return AttendanceResult.Failure(validation, validationDetail!);
        }

        var reason = ScheduleRules.Trim(request.Reason);
        if (reason is null)
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.ValidationError,
                "A reason is required when changing a recorded attendance.");
        }

        if (reason.Length > ReasonMaxLength)
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.ValidationError,
                $"Reason cannot be longer than {ReasonMaxLength} characters.");
        }

        var before = JsonSerializer.Serialize(AttendanceSnapshot(attendance));

        attendance.Status = AttendanceStatus.Normalize(request.Status)!;
        attendance.CheckInAt = request.CheckInAt?.UtcDateTime;
        attendance.CheckOutAt = request.CheckOutAt?.UtcDateTime;
        attendance.Notes = ScheduleRules.Trim(request.Notes);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.Entry(attendance).State = EntityState.Detached;

            return AttendanceResult.Failure(
                AttendanceErrorCodes.ConcurrencyConflict,
                "The attendance was changed by someone else. Reload it and try again.");
        }

        var response = await BuildAttendanceAsync(attendance, session, cancellationToken);
        await auditWriter.TryWriteAsync(
            actor.UserId,
            "UpdateAttendance",
            "Attendance",
            attendance.AttendanceId,
            reason,
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return AttendanceResult.Success(response);
    }

    public Task<AttendanceResult> LockPtAsync(
        Guid ptSessionId,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken)
        => SetPtLockAsync(ptSessionId, isLocked: true, reason, actor, ipAddress, cancellationToken);

    public Task<AttendanceResult> UnlockPtAsync(
        Guid ptSessionId,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken)
        => SetPtLockAsync(ptSessionId, isLocked: false, reason, actor, ipAddress, cancellationToken);

    public Task<AttendanceSessionResult> LockAsync(
        Guid sessionId,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
        => SetLockAsync(sessionId, isLocked: true, reason, actor, ipAddress, cancellationToken);

    public Task<AttendanceSessionResult> UnlockAsync(
        Guid sessionId,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default)
        => SetLockAsync(sessionId, isLocked: false, reason, actor, ipAddress, cancellationToken);

    /// <summary>
    /// ATT-003. Locking flags the session and every row of it, so both the session check in
    /// RecordAsync and the per-row check in UpdateAsync agree; unlocking clears both again.
    /// Repeating either call returns the current roster without a second audit row.
    /// </summary>
    private async Task<AttendanceSessionResult> SetLockAsync(
        Guid sessionId,
        bool isLocked,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.SessionNotFound,
                "The class session was not found.");
        }

        if (isLocked)
        {
            if (!ScheduleRules.HasStarted(session.StartAt, DateTime.UtcNow))
            {
                return AttendanceSessionResult.Failure(
                    AttendanceErrorCodes.SessionClosed,
                    "Attendance cannot be locked before the session starts.");
            }

            if (!await CanRecordAsync(sessionId, actor, cancellationToken))
            {
                return AttendanceSessionResult.Failure(
                    AttendanceErrorCodes.Forbidden,
                    "Only staff or the coach assigned to the session can lock its attendance.");
            }
        }
        else if (!actor.IsCenterManager)
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.Forbidden,
                "Only a center manager can unlock attendance.");
        }

        var rows = await db.Attendances
            .Where(row => row.BookingId != null
                && db.Bookings.Any(booking =>
                    booking.BookingId == row.BookingId && booking.SessionId == sessionId))
            .ToListAsync(cancellationToken);

        var alreadyInState = isLocked
            ? session.AttendanceLockedAt is not null
            : session.AttendanceLockedAt is null && rows.All(row => !row.IsLocked);

        if (alreadyInState)
        {
            return AttendanceSessionResult.Success(await BuildRosterAsync(session, cancellationToken));
        }

        var trimmedReason = ScheduleRules.Trim(reason);
        if (!isLocked && trimmedReason is null)
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.ValidationError,
                "A reason is required when unlocking attendance.");
        }

        if (trimmedReason is { Length: > ReasonMaxLength })
        {
            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.ValidationError,
                $"Reason cannot be longer than {ReasonMaxLength} characters.");
        }

        var before = JsonSerializer.Serialize(new
        {
            session.AttendanceLockedAt,
            IsLocked = session.AttendanceLockedAt is not null,
            LockedRows = rows.Count(row => row.IsLocked),
            AttendanceRows = rows.Count,
        });

        session.AttendanceLockedAt = isLocked ? DateTime.UtcNow : null;
        foreach (var row in rows)
        {
            row.IsLocked = isLocked;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();

            return AttendanceSessionResult.Failure(
                AttendanceErrorCodes.ConcurrencyConflict,
                "The attendance was changed by someone else. Reload it and try again.");
        }

        var roster = await BuildRosterAsync(session, cancellationToken);
        var action = isLocked ? "LockAttendance" : "UnlockAttendance";
        await auditWriter.TryWriteAsync(
            actor.UserId,
            action,
            "ClassSession",
            sessionId,
            trimmedReason ?? "Attendance locked after the session.",
            ipAddress,
            before,
            JsonSerializer.Serialize(new
            {
                IsLocked = isLocked,
                session.AttendanceLockedAt,
                LockedRows = rows.Count,
            }),
            cancellationToken);

        return AttendanceSessionResult.Success(roster);
    }

    /// <summary>
    /// ATT-003. A PT session has no session-level lock column, so the lock is carried only by
    /// the single attendance row of that session. Locking is staff-or-assigned-coach only,
    /// unlocking is center-manager only, and repeating the call returns the current row without
    /// a second audit entry.
    /// </summary>
    private async Task<AttendanceResult> SetPtLockAsync(
        Guid ptSessionId,
        bool isLocked,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var session = await db.PTSessions
            .FirstOrDefaultAsync(item => item.PTSessionId == ptSessionId, cancellationToken);

        if (session is null)
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.PtSessionNotFound,
                "The PT session was not found.");
        }

        if (isLocked)
        {
            if (!await IsPtCoachAsync(session.CoachId, actor, cancellationToken))
            {
                return AttendanceResult.Failure(
                    AttendanceErrorCodes.Forbidden,
                    "Only staff or the coach assigned to the PT session can lock its attendance.");
            }
        }
        else if (!actor.IsCenterManager)
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.Forbidden,
                "Only a center manager can unlock PT attendance.");
        }

        var attendance = await db.Attendances
            .FirstOrDefaultAsync(item => item.PTSessionId == ptSessionId, cancellationToken);

        if (attendance is null)
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.PtSessionNotFound,
                "The PT session has no attendance record.");
        }

        var alreadyInState = isLocked
            ? attendance.IsLocked
            : !attendance.IsLocked;

        if (alreadyInState)
        {
            return AttendanceResult.Success(await BuildAttendanceAsync(attendance, ptSessionId, cancellationToken));
        }

        var trimmedReason = ScheduleRules.Trim(reason);
        if (!isLocked && trimmedReason is null)
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.ValidationError,
                "A reason is required when unlocking PT attendance.");
        }

        if (trimmedReason is { Length: > ReasonMaxLength })
        {
            return AttendanceResult.Failure(
                AttendanceErrorCodes.ValidationError,
                $"Reason cannot be longer than {ReasonMaxLength} characters.");
        }

        var before = JsonSerializer.Serialize(AttendanceSnapshot(attendance));

        attendance.IsLocked = isLocked;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();

            return AttendanceResult.Failure(
                AttendanceErrorCodes.ConcurrencyConflict,
                "The attendance was changed by someone else. Reload it and try again.");
        }

        var response = await BuildAttendanceAsync(attendance, ptSessionId, cancellationToken);
        var action = isLocked ? "LockPtAttendance" : "UnlockPtAttendance";
        await auditWriter.TryWriteAsync(
            actor.UserId,
            action,
            "Attendance",
            attendance.AttendanceId,
            trimmedReason ?? "PT attendance locked after the session.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return AttendanceResult.Success(response);
    }

    private static object AttendanceSnapshot(Attendance attendance) => new
    {
        attendance.AttendanceId,
        attendance.MemberId,
        attendance.BookingId,
        attendance.Status,
        attendance.CheckInAt,
        attendance.CheckOutAt,
        attendance.Notes,
    };

    /// <summary>
    /// The batch is validated before anything is written, so a request with one bad row
    /// never leaves the session half marked.
    /// </summary>
    private static string? ValidationError(RecordAttendanceRequest request, out string? detail)
    {
        detail = null;

        if (request.Entries is null || request.Entries.Count == 0)
        {
            detail = "At least one attendance entry is required.";
            return AttendanceErrorCodes.ValidationError;
        }

        if (request.Entries.Any(entry => entry.BookingId == Guid.Empty))
        {
            detail = "Every entry must reference a booking.";
            return AttendanceErrorCodes.ValidationError;
        }

        if (request.Entries.Select(entry => entry.BookingId).Distinct().Count() != request.Entries.Count)
        {
            detail = "The same booking appears more than once in the request.";
            return AttendanceErrorCodes.ValidationError;
        }

        foreach (var entry in request.Entries)
        {
            if (EntryValidationError(
                    entry.Status,
                    entry.CheckInAt,
                    entry.CheckOutAt,
                    entry.Notes,
                    out detail) is { } code)
            {
                return code;
            }
        }

        return null;
    }

    /// <summary>
    /// Field rules shared by recording and editing. The notes limit is checked here rather
    /// than left to the database so an over-long note is reported as a validation error and
    /// not as a failed insert.
    /// </summary>
    private static string? EntryValidationError(
        string? status,
        DateTimeOffset? checkInAt,
        DateTimeOffset? checkOutAt,
        string? notes,
        out string? detail)
    {
        detail = null;

        if (AttendanceStatus.Normalize(status) is null)
        {
            detail = "Status must be Present, Absent, Late, Excused or NoShow.";
            return AttendanceErrorCodes.ValidationError;
        }

        if (checkOutAt is not null && (checkInAt is null || checkOutAt < checkInAt))
        {
            detail = "CheckOutAt requires CheckInAt and cannot be earlier.";
            return AttendanceErrorCodes.ValidationError;
        }

        if (ScheduleRules.Trim(notes) is { Length: > NotesMaxLength })
        {
            detail = $"Notes cannot be longer than {NotesMaxLength} characters.";
            return AttendanceErrorCodes.ValidationError;
        }

        return null;
    }

    private async Task<bool> CanRecordAsync(
        Guid sessionId,
        AttendanceActor actor,
        CancellationToken cancellationToken)
    {
        if (actor.IsStaff)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return false;
        }

        var coach = await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == actor.UserId, cancellationToken);

        if (coach is null)
        {
            return false;
        }

        return await db.ClassCoaches.AnyAsync(
            assignment => assignment.SessionId == sessionId
                && assignment.CoachId == coach.EmployeeId
                && assignment.EndedAt == null,
            cancellationToken);
    }

    /// <summary>
    /// PT attendance permission: staff always, otherwise the coach assigned to the PT session.
    /// </summary>
    private async Task<bool> IsPtCoachAsync(
        Guid coachId,
        AttendanceActor actor,
        CancellationToken cancellationToken)
    {
        if (actor.IsStaff)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return false;
        }

        return await db.Employees.AnyAsync(
            employee => employee.EmployeeId == coachId && employee.UserId == actor.UserId,
            cancellationToken);
    }

    private async Task<AttendanceResponse> BuildAttendanceAsync(
        Attendance attendance,
        ClassSession session,
        CancellationToken cancellationToken)
    {
        var memberName = await db.Members
            .AsNoTracking()
            .Where(item => item.MemberId == attendance.MemberId)
            .Select(item => item.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new AttendanceResponse
        {
            AttendanceId = attendance.AttendanceId,
            SessionId = session.SessionId,
            BookingId = attendance.BookingId ?? Guid.Empty,
            MemberId = attendance.MemberId,
            MemberName = memberName,
            Status = attendance.Status,
            CheckInAt = attendance.CheckInAt,
            CheckOutAt = attendance.CheckOutAt,
            Notes = attendance.Notes,
            RecordedAt = attendance.RecordedAt,
            IsLocked = attendance.IsLocked,
        };
    }

    private async Task<AttendanceResponse> BuildAttendanceAsync(
        Attendance attendance,
        Guid ptSessionId,
        CancellationToken cancellationToken)
    {
        var memberName = await db.Members
            .AsNoTracking()
            .Where(item => item.MemberId == attendance.MemberId)
            .Select(item => item.FullName)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new AttendanceResponse
        {
            AttendanceId = attendance.AttendanceId,
            SessionId = Guid.Empty,
            PTSessionId = ptSessionId,
            BookingId = Guid.Empty,
            MemberId = attendance.MemberId,
            MemberName = memberName,
            Status = attendance.Status,
            CheckInAt = attendance.CheckInAt,
            CheckOutAt = attendance.CheckOutAt,
            Notes = attendance.Notes,
            RecordedAt = attendance.RecordedAt,
            IsLocked = attendance.IsLocked,
        };
    }

    private async Task<SessionAttendanceResponse> BuildRosterAsync(
        ClassSession session,
        CancellationToken cancellationToken)
    {
        var className = await db.Classes
            .AsNoTracking()
            .Where(item => item.ClassId == session.ClassId)
            .Select(item => item.ClassName)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        // Roster = confirmed bookings of the session, with the attendance row when the
        // member has already been marked. Bookings and attendance stay independent; a row
        // marked before its booking was cancelled stays visible so the history is not lost.
        var records = await (from booking in db.Bookings.AsNoTracking()
                             join member in db.Members on booking.MemberId equals member.MemberId
                             join attendance in db.Attendances on booking.BookingId equals attendance.BookingId into marks
                             from mark in marks.DefaultIfEmpty()
                             where booking.SessionId == session.SessionId
                                 && (booking.Status == ScheduleRules.Confirmed || mark != null)
                             orderby member.FullName, booking.BookedAt
                             select new AttendanceRecordResponse
                             {
                                 BookingId = booking.BookingId,
                                 MemberId = booking.MemberId,
                                 MemberName = member.FullName,
                                 AttendanceId = mark == null ? null : mark.AttendanceId,
                                 Status = mark == null ? null : mark.Status,
                                 CheckInAt = mark == null ? null : mark.CheckInAt,
                                 CheckOutAt = mark == null ? null : mark.CheckOutAt,
                                 RecordedAt = mark == null ? null : mark.RecordedAt,
                                 Notes = mark == null ? null : mark.Notes,
                                 IsLocked = mark != null && mark.IsLocked,
                             })
            .ToListAsync(cancellationToken);

        return new SessionAttendanceResponse
        {
            SessionId = session.SessionId,
            ClassId = session.ClassId,
            ClassName = className,
            StartAt = session.StartAt,
            EndAt = session.EndAt,
            SessionStatus = session.Status,
            IsLocked = session.AttendanceLockedAt is not null,
            AttendanceLockedAt = session.AttendanceLockedAt,
            Records = records,
        };
    }
}
