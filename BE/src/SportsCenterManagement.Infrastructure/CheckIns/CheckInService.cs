using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.CheckIns;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Memberships;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.CheckIns;

/// <summary>
/// Front-desk check-in. The receptionist identifies the member's booking; the server decides
/// whether the arrival is inside the allowed window, writes the attendance row and audits it.
/// A check-in is the same Attendance row the coach later completes, so the two views never diverge.
/// </summary>
public sealed class CheckInService(SportsCenterDbContext db, AuditWriter auditWriter) : ICheckInService
{
    private static readonly TimeSpan EarlyWindow = TimeSpan.FromMinutes(90);

    public async Task<CheckInDayResponse> GetDayAsync(
        DateOnly? localDate,
        CancellationToken cancellationToken = default)
    {
        var day = localDate ?? CentreTime.LocalDate(DateTime.UtcNow);
        var dayStartUtc = CentreTime.LocalDayStartUtc(day);
        var dayEndUtc = dayStartUtc.AddDays(1);

        var sessions = await db.ClassSessions
            .AsNoTracking()
            .Where(session => session.StartAt >= dayStartUtc && session.StartAt < dayEndUtc)
            .OrderBy(session => session.StartAt)
            .ToListAsync(cancellationToken);

        if (sessions.Count == 0)
        {
            return new CheckInDayResponse { Date = day, Sessions = [] };
        }

        var sessionIds = sessions.Select(session => session.SessionId).ToList();

        var bookings = await db.Bookings
            .AsNoTracking()
            .Where(booking => sessionIds.Contains(booking.SessionId) && booking.Status == "Confirmed")
            .ToListAsync(cancellationToken);

        var bookingIds = bookings.Select(booking => booking.BookingId).ToList();

        var attendances = bookingIds.Count == 0
            ? []
            : await db.Attendances
                .AsNoTracking()
                .Where(attendance => attendance.BookingId.HasValue && bookingIds.Contains(attendance.BookingId.Value))
                .ToListAsync(cancellationToken);

        var attendanceByBooking = attendances.ToDictionary(attendance => attendance.BookingId!.Value);

        var memberIds = bookings.Select(booking => booking.MemberId).Distinct().ToList();
        var members = memberIds.Count == 0
            ? new Dictionary<Guid, Member>()
            : await db.Members
                .AsNoTracking()
                .Where(member => memberIds.Contains(member.MemberId))
                .ToDictionaryAsync(member => member.MemberId, cancellationToken);

        var membershipIds = bookings.Select(booking => booking.MembershipId).Distinct().ToList();
        var memberships = membershipIds.Count == 0
            ? new Dictionary<Guid, Membership>()
            : await db.Memberships
                .AsNoTracking()
                .Where(membership => membershipIds.Contains(membership.MembershipId))
                .ToDictionaryAsync(membership => membership.MembershipId, cancellationToken);

        var classIds = sessions.Select(session => session.ClassId).Distinct().ToList();
        var classes = await db.Classes
            .AsNoTracking()
            .Where(item => classIds.Contains(item.ClassId))
            .ToDictionaryAsync(item => item.ClassId, cancellationToken);

        var sportIds = classes.Values.Select(item => item.SportId).Distinct().ToList();
        var sports = sportIds.Count == 0
            ? new Dictionary<Guid, Activity>()
            : await db.Activities
                .AsNoTracking()
                .Where(activity => sportIds.Contains(activity.ActivityId))
                .ToDictionaryAsync(activity => activity.ActivityId, cancellationToken);

        var bookingsBySession = bookings
            .GroupBy(booking => booking.SessionId)
            .ToDictionary(group => group.Key, group => group.ToList());

        var sessionResponses = new List<CheckInSessionResponse>();

        foreach (var session in sessions)
        {
            if (!bookingsBySession.TryGetValue(session.SessionId, out var sessionBookings))
            {
                continue;
            }

            classes.TryGetValue(session.ClassId, out var sportClass);
            var sportName = sportClass is not null && sports.TryGetValue(sportClass.SportId, out var sport)
                ? sport.Name
                : string.Empty;

            var rows = sessionBookings
                .Select(booking =>
                {
                    members.TryGetValue(booking.MemberId, out var member);
                    memberships.TryGetValue(booking.MembershipId, out var membership);
                    attendanceByBooking.TryGetValue(booking.BookingId, out var attendance);

                    return new CheckInRowResponse
                    {
                        BookingId = booking.BookingId,
                        BookingNumber = booking.BookingNumber,
                        MemberId = booking.MemberId,
                        MemberName = member?.FullName ?? string.Empty,
                        MemberPhone = member?.PhoneNumber ?? string.Empty,
                        MembershipStatus = membership?.Status,
                        AttendanceId = attendance?.AttendanceId,
                        AttendanceStatus = attendance?.Status,
                        CheckInAt = attendance?.CheckInAt,
                        IsLocked = attendance?.IsLocked ?? session.AttendanceLockedAt is not null,
                    };
                })
                .OrderBy(row => row.MemberName)
                .ToList();

            sessionResponses.Add(new CheckInSessionResponse
            {
                SessionId = session.SessionId,
                ClassName = sportClass?.ClassName ?? string.Empty,
                SportName = sportName,
                StartAt = session.StartAt,
                EndAt = session.EndAt,
                Location = session.Location,
                Status = session.Status,
                Bookings = rows,
            });
        }

        return new CheckInDayResponse { Date = day, Sessions = sessionResponses };
    }

    public async Task<CheckInResult> CheckInAsync(
        CheckInRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var mutationLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var booking = await ResolveBookingAsync(request, cancellationToken);
        if (booking is null)
        {
            return CheckInResult.Failure(
                CheckInErrorCodes.NotFound,
                "No booking matches the supplied id or booking number.");
        }

        if (!string.Equals(booking.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
        {
            return CheckInResult.Failure(
                CheckInErrorCodes.NotConfirmed,
                "Only a confirmed booking can be checked in.");
        }

        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == booking.SessionId, cancellationToken);

        if (session is null)
        {
            return CheckInResult.Failure(
                CheckInErrorCodes.SessionNotFound,
                "The class session of this booking was not found.");
        }

        var utcNow = DateTime.UtcNow;
        var now = new DateTime(utcNow.Ticks - utcNow.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);
        if (now < session.StartAt - EarlyWindow || now > session.EndAt)
        {
            return CheckInResult.Failure(
                CheckInErrorCodes.WindowClosed,
                "Check-in opens 90 minutes before the session starts and closes when it ends.");
        }

        var attendance = await db.Attendances
            .FirstOrDefaultAsync(item => item.BookingId == booking.BookingId, cancellationToken);

        if (attendance is not null && (attendance.IsLocked || session.AttendanceLockedAt is not null))
        {
            return CheckInResult.Failure(
                CheckInErrorCodes.Locked,
                "Attendance of this session is locked.");
        }

        if (session.AttendanceLockedAt is not null)
        {
            return CheckInResult.Failure(
                CheckInErrorCodes.Locked,
                "Attendance of this session is locked.");
        }

        var member = await db.Members.AsNoTracking()
            .FirstOrDefaultAsync(item => item.MemberId == booking.MemberId, cancellationToken);
        if (member is null || member.Status != "Active")
            return CheckInResult.Failure(CheckInErrorCodes.MemberBlocked, "Only active members can check in.");

        // Resolve the exact reserved membership, never another active package owned by the member.
        var access = await MembershipAccess.ResolveAsync(db, booking.MemberId, booking.MembershipId, now, cancellationToken);
        if (access.Membership is not { } membership)
            return CheckInResult.Failure(access.ErrorCode!, access.Detail!);

        var benefits = MembershipAccess.Benefits(membership);
        var groupClass = MembershipAccess.FindBenefit(benefits, MembershipUsage.GroupClassBenefit);
        if (groupClass is null)
            return CheckInResult.Failure(CheckInErrorCodes.BenefitInvalid, "The membership does not include group classes.");

        if (!groupClass.IsUnlimited && (groupClass.Value.HasValue || groupClass.WeeklyLimit is null))
        {
            var allowance = groupClass.Value ?? 0;
            var committed = await MembershipUsage.CommittedAsync(db, membership.MembershipId, groupClass.Type, cancellationToken);
            // This confirmed booking already reserves one slot, including the last available slot.
            if (allowance <= 0 || committed > allowance)
                return CheckInResult.Failure(CheckInErrorCodes.InsufficientCredit, "The membership class allowance is no longer sufficient for its reservations.");
        }

        var sportId = await db.Classes.AsNoTracking().Where(item => item.ClassId == session.ClassId)
            .Select(item => (Guid?)item.SportId).FirstOrDefaultAsync(cancellationToken);
        if (sportId is null || !await MembershipAccess.CoversSportAsync(db, benefits, sportId.Value, cancellationToken))
            return CheckInResult.Failure(CheckInErrorCodes.BenefitInvalid, "The membership does not cover this sport.");
        if (session.Status == ScheduleRules.Cancelled)
            return CheckInResult.Failure(CheckInErrorCodes.SessionCancelled, "The class session was cancelled.");

        if (attendance is null)
        {
            attendance = new Attendance
            {
                AttendanceId = Guid.NewGuid(),
                MemberId = booking.MemberId,
                BookingId = booking.BookingId,
                Status = "Present",
                CheckInAt = now,
                RecordedBy = actorUserId ?? string.Empty,
                RecordedAt = now,
                IsLocked = false,
            };

            db.Attendances.Add(attendance);
        }
        else if (attendance.CheckInAt is null)
        {
            attendance.CheckInAt = now;
            attendance.RecordedAt = now;
            attendance.RecordedBy = actorUserId ?? string.Empty;
            if (string.Equals(attendance.Status, "Absent", StringComparison.OrdinalIgnoreCase))
            {
                attendance.Status = "Present";
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return CheckInResult.Failure(
                CheckInErrorCodes.ConcurrencyConflict,
                "The attendance row changed while the check-in was being saved.");
        }

        var sportClass = await db.Classes
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ClassId == session.ClassId, cancellationToken);

        var response = new CheckInResponse
        {
            AttendanceId = attendance.AttendanceId,
            BookingId = booking.BookingId,
            SessionId = session.SessionId,
            MemberId = booking.MemberId,
            MemberName = member?.FullName ?? string.Empty,
            ClassName = sportClass?.ClassName ?? string.Empty,
            StartAt = session.StartAt,
            CheckInAt = attendance.CheckInAt,
            Status = attendance.Status,
        };

        await auditWriter.TryWriteAsync(
            actorUserId,
            "CheckInMember",
            "Attendance",
            attendance.AttendanceId,
            "Member checked in at the front desk.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return CheckInResult.Success(response);
    }

    private async Task<Booking?> ResolveBookingAsync(
        CheckInRequest request,
        CancellationToken cancellationToken)
    {
        if (request.BookingId is { } bookingId)
        {
            return await db.Bookings
                .FirstOrDefaultAsync(booking => booking.BookingId == bookingId, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(request.BookingNumber))
        {
            var number = request.BookingNumber.Trim();
            return await db.Bookings
                .FirstOrDefaultAsync(booking => booking.BookingNumber == number, cancellationToken);
        }

        return null;
    }
}
