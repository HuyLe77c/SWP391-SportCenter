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
    /// The batch is validated before anything is written, so a request with one bad row
    /// never leaves the session half marked.
    /// </summary>
    private static string? ValidationError(RecordAttendanceRequest request, out string? detail)
    {
        detail = null;

        if (request.Entries.Count == 0)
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

        if (request.Entries.Any(entry => AttendanceStatus.Normalize(entry.Status) is null))
        {
            detail = "Status must be Present, Absent, Late, Excused or NoShow.";
            return AttendanceErrorCodes.ValidationError;
        }

        if (request.Entries.Any(entry =>
                entry.CheckOutAt is not null
                && (entry.CheckInAt is null || entry.CheckOutAt < entry.CheckInAt)))
        {
            detail = "CheckOutAt requires CheckInAt and cannot be earlier.";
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
        // member has already been marked. Bookings and attendance stay independent.
        var records = await (from booking in db.Bookings.AsNoTracking()
                             join member in db.Members on booking.MemberId equals member.MemberId
                             join attendance in db.Attendances on booking.BookingId equals attendance.BookingId into marks
                             from mark in marks.DefaultIfEmpty()
                             where booking.SessionId == session.SessionId
                                 && booking.Status == ScheduleRules.Confirmed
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
