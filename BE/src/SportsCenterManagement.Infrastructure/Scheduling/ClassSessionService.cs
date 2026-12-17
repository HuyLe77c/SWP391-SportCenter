using SportsCenterManagement.Infrastructure.Memberships;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Contracts.Sessions;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Scheduling;

public sealed class ClassSessionService(
    SportsCenterDbContext db,
    AuditWriter auditWriter,
    NotificationPublisher notifications) : IClassSessionService
{
    private const string SportType = ScheduleRules.SportActivityType;

    public async Task<SessionPageResponse> SearchAsync(
        SessionQuery query,
        SessionScope scope,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        var sessions = db.ClassSessions.AsNoTracking();

        switch (scope)
        {
            case SessionScope.Coach:
                var coachId = await ResolveCoachIdAsync(actorUserId, cancellationToken);
                if (coachId is null)
                {
                    return EmptyPage(query);
                }

                var ownerId = coachId.Value;
                sessions = sessions.Where(session => db.ClassCoaches.Any(assignment =>
                    assignment.SessionId == session.SessionId
                    && assignment.CoachId == ownerId
                    && assignment.EndedAt == null));
                break;

            case SessionScope.Member:
                var now = DateTime.UtcNow;
                sessions = sessions.Where(session => session.StartAt > now
                    && (session.Status == ScheduleRules.Open || session.Status == ScheduleRules.Full)
                    && db.Classes.Any(sportClass =>
                        sportClass.ClassId == session.ClassId
                        && sportClass.Status == ScheduleRules.Published));
                break;

            default:
                if (query.CoachId is { } coachFilter)
                {
                    sessions = sessions.Where(session => db.ClassCoaches.Any(assignment =>
                        assignment.SessionId == session.SessionId
                        && assignment.CoachId == coachFilter
                        && assignment.EndedAt == null));
                }

                break;
        }

        if (query.ClassId is { } classId)
        {
            sessions = sessions.Where(session => session.ClassId == classId);
        }

        if (query.SportId is { } sportId)
        {
            sessions = sessions.Where(session => db.Classes.Any(sportClass =>
                sportClass.ClassId == session.ClassId && sportClass.SportId == sportId));
        }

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
        var items = await ApplySort(sessions, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(session => new SessionResponse
            {
                SessionId = session.SessionId,
                ClassId = session.ClassId,
                ClassNumber = db.Classes
                    .Where(sportClass => sportClass.ClassId == session.ClassId)
                    .Select(sportClass => sportClass.ClassNumber)
                    .FirstOrDefault() ?? string.Empty,
                RegistrationType = db.Classes
                    .Where(sportClass => sportClass.ClassId == session.ClassId)
                    .Select(sportClass => sportClass.RegistrationType)
                    .FirstOrDefault() ?? RegistrationTypes.Both,
                ClassName = db.Classes
                    .Where(sportClass => sportClass.ClassId == session.ClassId)
                    .Select(sportClass => sportClass.ClassName)
                    .FirstOrDefault() ?? string.Empty,
                SportId = db.Classes
                    .Where(sportClass => sportClass.ClassId == session.ClassId)
                    .Select(sportClass => sportClass.SportId)
                    .FirstOrDefault(),
                SportName = db.Classes
                    .Where(sportClass => sportClass.ClassId == session.ClassId)
                    .Join(
                        db.Activities,
                        sportClass => sportClass.SportId,
                        sport => sport.ActivityId,
                        (sportClass, sport) => sport.Name)
                    .FirstOrDefault() ?? string.Empty,
                StartAt = session.StartAt,
                EndAt = session.EndAt,
                Capacity = session.Capacity,
                BookedCount = db.Bookings.Count(booking =>
                    booking.SessionId == session.SessionId && booking.Status == ScheduleRules.Confirmed),
                Location = session.Location,
                RoomId = session.RoomId,
                RoomCode = session.RoomId == null
                    ? null
                    : db.Rooms.Where(room => room.RoomId == session.RoomId).Select(room => room.Code).FirstOrDefault(),
                RoomName = session.RoomId == null
                    ? null
                    : db.Rooms.Where(room => room.RoomId == session.RoomId).Select(room => room.Name).FirstOrDefault(),
                Status = session.Status,
                Notes = session.Notes,
                AttendanceLockedAt = session.AttendanceLockedAt,
                Coaches = db.ClassCoaches
                    .Where(assignment => assignment.SessionId == session.SessionId && assignment.EndedAt == null)
                    .Join(
                        db.Employees,
                        assignment => assignment.CoachId,
                        employee => employee.EmployeeId,
                        (assignment, employee) => new SessionCoachResponse
                        {
                            ClassCoachId = assignment.ClassCoachId,
                            CoachId = assignment.CoachId,
                            EmployeeNumber = employee.EmployeeNumber,
                            FullName = employee.FullName,
                            AssignedAt = assignment.AssignedAt,
                        })
                    .ToList(),
                CreatedAt = session.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return new SessionPageResponse
        {
            Items = items,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize),
        };
    }

    public async Task<SessionResult> GetAsync(
        Guid sessionId,
        SessionScope scope,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        var session = await db.ClassSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return SessionResult.Failure(SessionErrorCodes.NotFound, "The class session was not found.");
        }

        if (scope == SessionScope.Coach)
        {
            var coachId = await ResolveCoachIdAsync(actorUserId, cancellationToken);
            var assigned = coachId is not null
                && await db.ClassCoaches.AnyAsync(
                    assignment => assignment.SessionId == sessionId
                        && assignment.CoachId == coachId.Value
                        && assignment.EndedAt == null,
                    cancellationToken);

            if (!assigned)
            {
                return SessionResult.Failure(
                    SessionErrorCodes.Forbidden,
                    "A coach can only read the sessions assigned to them.");
            }
        }
        else if (scope == SessionScope.Member)
        {
            var now = DateTime.UtcNow;
            var isPublishedFutureSession = session.StartAt > now
                && session.Status is ScheduleRules.Open or ScheduleRules.Full
                && await db.Classes.AnyAsync(
                    sportClass => sportClass.ClassId == session.ClassId
                        && sportClass.Status == ScheduleRules.Published,
                    cancellationToken);

            if (!isPublishedFutureSession)
            {
                return SessionResult.Failure(
                    SessionErrorCodes.Forbidden,
                    "Only published, upcoming sessions are visible to a member.");
            }
        }

        return SessionResult.Success(await ToResponseAsync(session, cancellationToken));
    }

    public async Task<SessionResult> CreateAsync(
        CreateSessionRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var sportClass = await db.Classes
            .FirstOrDefaultAsync(item => item.ClassId == request.ClassId, cancellationToken);

        if (sportClass is null)
        {
            return SessionResult.Failure(SessionErrorCodes.ClassNotFound, "The class was not found.");
        }

        if (sportClass.Status == ScheduleRules.Archived)
        {
            return SessionResult.Failure(
                SessionErrorCodes.ClassArchived,
                "An archived class cannot get new sessions.");
        }

        var now = DateTime.UtcNow;
        var startAt = request.StartAt.UtcDateTime;
        if (ScheduleRules.HasStarted(startAt, now))
        {
            return SessionResult.Failure(
                SessionErrorCodes.InPast,
                "A session cannot be scheduled in the past.");
        }

        if (!TryResolveWindow(
                startAt,
                request.EndAt?.UtcDateTime,
                TimeSpan.FromMinutes(sportClass.DurationMinutes),
                out var endAt))
        {
            return SessionResult.Failure(
                SessionErrorCodes.InvalidTime,
                "EndAt must be after StartAt.");
        }

        var capacity = request.Capacity ?? sportClass.MaxMembers;
        if (capacity <= 0 || capacity > sportClass.MaxMembers)
        {
            return SessionResult.Failure(
                SessionErrorCodes.InvalidCapacity,
                $"Capacity must be between 1 and the class default capacity of {sportClass.MaxMembers}.");
        }

        Employee? coach = null;
        if (request.CoachId is { } coachId)
        {
            coach = await db.Employees
                .FirstOrDefaultAsync(item => item.EmployeeId == coachId, cancellationToken);

            if (coach is null)
            {
                return SessionResult.Failure(SessionErrorCodes.CoachNotFound, "The coach was not found.");
            }

            var unavailable = await CoachAvailability.UnavailableReasonAsync(db, coach, cancellationToken);
            if (unavailable is not null)
            {
                return SessionResult.Failure(SessionErrorCodes.CoachNotAvailable, unavailable);
            }

            if (await CoachAvailability.HasConflictAsync(
                    db,
                    coach.EmployeeId,
                    startAt,
                    endAt,
                    null,
                    cancellationToken))
            {
                return SessionResult.Failure(
                    SessionErrorCodes.CoachTimeConflict,
                    "The coach already has an assignment or a PT session in this time range.");
            }
        }

        // Opening hours apply to every session, with or without a room.
        if (!CentreTime.IsWithinWindow(startAt, endAt))
        {
            return SessionResult.Failure(
                SessionErrorCodes.InvalidTime,
                $"Class sessions must run between {CentreTime.OperatingStartHour:D2}:00 and {CentreTime.OperatingEndHour:D2}:00 Asia/Ho_Chi_Minh.");
        }

        Room? room = null;
        if (request.RoomId is { } roomId)
        {
            var roomValidation = await ValidateRoomWindowAsync(
                roomId,
                startAt,
                endAt,
                capacity,
                null,
                cancellationToken);
            if (roomValidation.Error is { } roomError)
            {
                return roomError;
            }

            room = roomValidation.Room;
        }

        var session = new ClassSession
        {
            SessionId = Guid.NewGuid(),
            ClassId = sportClass.ClassId,
            RoomId = room?.RoomId,
            StartAt = startAt,
            EndAt = endAt,
            Capacity = capacity,
            Location = ScheduleRules.Trim(request.Location) ?? room?.Name,
            Status = sportClass.Status == ScheduleRules.Published
                ? ScheduleRules.Open
                : ScheduleRules.Scheduled,
            Notes = ScheduleRules.Trim(request.Notes),
            CreatedAt = now,
            CreatedBy = actorUserId,
        };

        db.ClassSessions.Add(session);

        if (coach is not null)
        {
            db.ClassCoaches.Add(new ClassCoach
            {
                ClassCoachId = Guid.NewGuid(),
                SessionId = session.SessionId,
                CoachId = coach.EmployeeId,
                AssignedAt = now,
                AssignedBy = actorUserId,
            });
        }

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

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
            return SessionResult.Failure(
                SessionErrorCodes.ConcurrencyConflict,
                "The session could not be created because it conflicts with existing data.");
        }

        var response = await ToResponseAsync(session, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "CreateClassSession",
            "ClassSession",
            session.SessionId,
            coach is null ? "Class session created." : "Class session created with a coach.",
            ipAddress,
            null,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return SessionResult.Success(response);
    }

    public async Task<SessionResult> UpdateAsync(
        Guid sessionId,
        UpdateSessionRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return SessionResult.Failure(SessionErrorCodes.NotFound, "The class session was not found.");
        }

        if (GuardBeforeStart(session, DateTime.UtcNow) is { } guarded)
        {
            return guarded;
        }

        var sportClass = await db.Classes
            .FirstOrDefaultAsync(item => item.ClassId == session.ClassId, cancellationToken);

        if (sportClass is null)
        {
            return SessionResult.Failure(SessionErrorCodes.ClassNotFound, "The class was not found.");
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(session, cancellationToken));
        var changed = false;

        var effectiveCapacity = request.Capacity ?? session.Capacity;
        var effectiveRoomId = request.RoomId ?? session.RoomId;
        if ((request.RoomId is not null || request.Capacity is not null)
            && !CentreTime.IsWithinWindow(session.StartAt, session.EndAt))
        {
            return SessionResult.Failure(
                SessionErrorCodes.InvalidTime,
                $"Class sessions must run between {CentreTime.OperatingStartHour:D2}:00 and {CentreTime.OperatingEndHour:D2}:00 Asia/Ho_Chi_Minh.");
        }

        Room? selectedRoom = null;
        if (effectiveRoomId is { } roomId && (request.RoomId is not null || request.Capacity is not null))
        {
            var roomValidation = await ValidateRoomWindowAsync(
                roomId,
                session.StartAt,
                session.EndAt,
                effectiveCapacity,
                sessionId,
                cancellationToken);
            if (roomValidation.Error is { } roomError)
            {
                return roomError;
            }

            selectedRoom = roomValidation.Room;
        }

        if (request.Capacity is { } capacity)
        {
            if (capacity <= 0 || capacity > sportClass.MaxMembers)
            {
                return SessionResult.Failure(
                    SessionErrorCodes.InvalidCapacity,
                    $"Capacity must be between 1 and the class default capacity of {sportClass.MaxMembers}.");
            }

            var confirmedBookings = await db.Bookings.CountAsync(
                booking => booking.SessionId == sessionId && booking.Status == ScheduleRules.Confirmed,
                cancellationToken);

            if (capacity < confirmedBookings)
            {
                return SessionResult.Failure(
                    SessionErrorCodes.HasBookings,
                    $"The capacity cannot be lower than the {confirmedBookings} confirmed booking(s).");
            }

            session.Capacity = capacity;
            if (session.Status == ScheduleRules.Full && capacity > confirmedBookings)
            {
                session.Status = ScheduleRules.Open;
            }
            else if (session.Status == ScheduleRules.Open && confirmedBookings > 0 && confirmedBookings >= capacity)
            {
                session.Status = ScheduleRules.Full;
            }
            changed = true;
        }

        if (request.RoomId is not null && selectedRoom is not null && session.RoomId != selectedRoom.RoomId)
        {
            session.RoomId = selectedRoom.RoomId;
            if (request.Location is null)
            {
                // The shown location follows the new room unless the caller sets one.
                session.Location = selectedRoom.Name;
            }
            changed = true;
        }

        if (request.Location is not null)
        {
            session.Location = ScheduleRules.Trim(request.Location);
            changed = true;
        }

        if (request.Notes is not null)
        {
            session.Notes = ScheduleRules.Trim(request.Notes);
            changed = true;
        }

        if (!changed)
        {
            return SessionResult.Success(await ToResponseAsync(session, cancellationToken));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SessionResult.Failure(
                SessionErrorCodes.ConcurrencyConflict,
                "The session was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(session, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "UpdateClassSession",
            "ClassSession",
            session.SessionId,
            "Class session updated.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return SessionResult.Success(response);
    }

    public async Task<SessionResult> RescheduleAsync(
        Guid sessionId,
        RescheduleSessionRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return SessionResult.Failure(SessionErrorCodes.NotFound, "The class session was not found.");
        }

        if (GuardBeforeStart(session, DateTime.UtcNow) is { } guarded)
        {
            return guarded;
        }

        var reason = request.Reason.Trim();
        if (reason.Length == 0)
        {
            return SessionResult.Failure(
                SessionErrorCodes.ValidationError,
                "A reschedule needs a reason so the change is traceable.");
        }

        var now = DateTime.UtcNow;
        var startAt = request.StartAt.UtcDateTime;
        if (ScheduleRules.HasStarted(startAt, now))
        {
            return SessionResult.Failure(
                SessionErrorCodes.InPast,
                "A session cannot be moved into the past.");
        }

        if (!TryResolveWindow(
                startAt,
                request.EndAt?.UtcDateTime,
                session.EndAt - session.StartAt,
                out var endAt))
        {
            return SessionResult.Failure(
                SessionErrorCodes.InvalidTime,
                "EndAt must be after StartAt.");
        }

        if (!CentreTime.IsWithinWindow(startAt, endAt))
        {
            return SessionResult.Failure(
                SessionErrorCodes.InvalidTime,
                $"Class sessions must run between {CentreTime.OperatingStartHour:D2}:00 and {CentreTime.OperatingEndHour:D2}:00 Asia/Ho_Chi_Minh.");
        }

        if (session.RoomId is { } currentRoomId)
        {
            var roomValidation = await ValidateRoomWindowAsync(
                currentRoomId,
                startAt,
                endAt,
                session.Capacity,
                sessionId,
                cancellationToken);
            if (roomValidation.Error is { } roomError)
            {
                return roomError;
            }
        }

        var coachIds = await db.ClassCoaches
            .Where(assignment => assignment.SessionId == sessionId && assignment.EndedAt == null)
            .Select(assignment => assignment.CoachId)
            .ToListAsync(cancellationToken);

        foreach (var coachId in coachIds)
        {
            if (await CoachAvailability.HasConflictAsync(
                    db,
                    coachId,
                    startAt,
                    endAt,
                    sessionId,
                    cancellationToken))
            {
                return SessionResult.Failure(
                    SessionErrorCodes.CoachTimeConflict,
                    "A coach assigned to this session already has another commitment in the new time range.");
            }
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(session, cancellationToken));
        var reservations = await db.Bookings.AsNoTracking()
            .Where(b => b.SessionId == sessionId && b.Status == ScheduleRules.Confirmed)
            .Select(b => new { b.MemberId, b.MembershipId }).ToListAsync(cancellationToken);
        if (reservations.Count > 0)
        {
            var members = reservations.Select(r => r.MemberId).ToArray();
            var overlaps = await (from b in db.Bookings
                join other in db.ClassSessions on b.SessionId equals other.SessionId
                where members.Contains(b.MemberId) && b.Status == ScheduleRules.Confirmed &&
                    other.SessionId != sessionId && other.Status != ScheduleRules.Cancelled &&
                    other.StartAt < endAt && other.EndAt > startAt
                select b.BookingId).AnyAsync(cancellationToken);
            if (overlaps || await db.PTSessions.AnyAsync(p => members.Contains(p.MemberId) &&
                (p.Status == ScheduleRules.Confirmed || p.Status == ScheduleRules.InProgress) &&
                p.StartAt < endAt && p.EndAt > startAt, cancellationToken))
                return SessionResult.Failure(SessionErrorCodes.HasBookings, "Lịch mới trùng giờ tập của học viên.");

            var ids = reservations.Select(r => r.MembershipId).ToArray();
            var memberships = await db.Memberships.AsNoTracking()
                .Where(m => ids.Contains(m.MembershipId)).ToListAsync(cancellationToken);
            foreach (var membership in memberships)
            {
                var benefit = MembershipAccess.FindBenefit(MembershipAccess.Benefits(membership), MembershipUsage.GroupClassBenefit);
                if (startAt < membership.StartAt || startAt >= membership.EndAt ||
                    (benefit?.WeeklyLimit is int limit && !await MembershipUsage.FitsWeeksAsync(
                        db, membership.MembershipId, [startAt], limit, cancellationToken, sessionId)))
                    return SessionResult.Failure(SessionErrorCodes.HasBookings, "Lịch mới vượt thời hạn hoặc hạn mức tuần của học viên.");
            }
        }
        // Replaying an already applied move must not publish a second event.
        if (session.StartAt == startAt && session.EndAt == endAt)
        {
            return SessionResult.Success(await ToResponseAsync(session, cancellationToken));
        }

        session.StartAt = startAt;
        session.EndAt = endAt;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SessionResult.Failure(
                SessionErrorCodes.ConcurrencyConflict,
                "The session was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(session, cancellationToken);
        var changeId = await auditWriter.TryWriteAsync(
            actorUserId,
            "RescheduleClassSession",
            "ClassSession",
            session.SessionId,
            reason,
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        var memberUserIds = await ConfirmedMemberUserIdsAsync(session.SessionId, cancellationToken);
        foreach (var memberUserId in memberUserIds)
        {
            await notifications.TryPublishAsync(
                memberUserId,
                NotificationTypes.SessionRescheduled,
                "Class session moved",
                $"A class session you booked moved to {CentreTime.LocalDate(session.StartAt):yyyy-MM-dd} at {session.StartAt.Add(CentreTime.Offset):HH:mm}.",
                changeId.HasValue ? "ChangeHistory" : "ClassSession",
                changeId,
                cancellationToken);
        }

        return SessionResult.Success(response);
    }

    public async Task<SessionResult> CancelAsync(
        Guid sessionId,
        CancelSessionRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return SessionResult.Failure(SessionErrorCodes.NotFound, "The class session was not found.");
        }

        if (GuardCancellable(session) is { } guarded)
        {
            return guarded;
        }

        var reason = request.Reason.Trim();
        if (reason.Length == 0)
        {
            return SessionResult.Failure(
                SessionErrorCodes.ValidationError,
                "A cancellation needs a reason.");
        }

        var before = JsonSerializer.Serialize(await ToResponseAsync(session, cancellationToken));
        var recipientUserIds = await ConfirmedMemberUserIdsAsync(session.SessionId, cancellationToken);
        var now = DateTime.UtcNow;
        session.Status = ScheduleRules.Cancelled;

        var activeBookings = await db.Bookings
            .Where(booking => booking.SessionId == sessionId && booking.Status == ScheduleRules.Confirmed)
            .ToListAsync(cancellationToken);

        foreach (var booking in activeBookings)
        {
            booking.Status = ScheduleRules.Cancelled;
            booking.CancelledAt = now;
            booking.CancelledBy = actorUserId;
            booking.CancellationReason = $"Session cancelled: {reason}";
        }

        var assignments = await db.ClassCoaches
            .Where(assignment => assignment.SessionId == sessionId && assignment.EndedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var assignment in assignments)
        {
            assignment.EndedAt = now;
            assignment.EndReason = reason;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return SessionResult.Failure(
                SessionErrorCodes.ConcurrencyConflict,
                "The session was changed by someone else. Reload it and try again.");
        }

        var response = await ToResponseAsync(session, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "CancelClassSession",
            "ClassSession",
            session.SessionId,
            reason,
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        foreach (var coachId in assignments.Select(assignment => assignment.CoachId).Distinct())
        {
            var coachUserId = await db.Employees
                .AsNoTracking()
                .Where(employee => employee.EmployeeId == coachId)
                .Select(employee => employee.UserId)
                .FirstOrDefaultAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(coachUserId))
            {
                recipientUserIds.Add(coachUserId);
            }
        }

        foreach (var recipientUserId in recipientUserIds.Distinct())
        {
            await notifications.TryPublishAsync(
                recipientUserId,
                NotificationTypes.SessionCancelled,
                "Class session cancelled",
                $"A class session booked for {CentreTime.LocalDate(session.StartAt):yyyy-MM-dd} was cancelled.",
                "ClassSession",
                session.SessionId,
                cancellationToken);
        }

        return SessionResult.Success(response);
    }

    public async Task<SessionResult> AssignCoachAsync(
        Guid sessionId,
        AssignCoachRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using var schedulingLock = await SchedulingMutationLock.AcquireAsync(db, cancellationToken);
        var session = await db.ClassSessions
            .FirstOrDefaultAsync(item => item.SessionId == sessionId, cancellationToken);

        if (session is null)
        {
            return SessionResult.Failure(SessionErrorCodes.NotFound, "The class session was not found.");
        }

        if (GuardBeforeStart(session, DateTime.UtcNow) is { } guarded)
        {
            return guarded;
        }

        var coach = await db.Employees
            .FirstOrDefaultAsync(item => item.EmployeeId == request.CoachId, cancellationToken);

        if (coach is null)
        {
            return SessionResult.Failure(SessionErrorCodes.CoachNotFound, "The coach was not found.");
        }

        var unavailable = await CoachAvailability.UnavailableReasonAsync(db, coach, cancellationToken);
        if (unavailable is not null)
        {
            return SessionResult.Failure(SessionErrorCodes.CoachNotAvailable, unavailable);
        }

        var currentAssignments = await db.ClassCoaches
            .Where(assignment => assignment.SessionId == sessionId && assignment.EndedAt == null)
            .ToListAsync(cancellationToken);

        if (currentAssignments.Any(assignment => assignment.CoachId == coach.EmployeeId))
        {
            return SessionResult.Failure(
                SessionErrorCodes.CoachAlreadyAssigned,
                "This coach is already assigned to the session.");
        }

        if (await CoachAvailability.HasConflictAsync(
                db,
                coach.EmployeeId,
                session.StartAt,
                session.EndAt,
                sessionId,
                cancellationToken))
        {
            return SessionResult.Failure(
                SessionErrorCodes.CoachTimeConflict,
                "The coach already has an assignment or a PT session in this time range.");
        }

        var reason = ScheduleRules.Trim(request.Reason);
        var before = JsonSerializer.Serialize(await ToResponseAsync(session, cancellationToken));
        var now = DateTime.UtcNow;

        foreach (var assignment in currentAssignments)
        {
            assignment.EndedAt = now;
            assignment.EndReason = reason ?? "Replaced by a new coach assignment.";
        }

        db.ClassCoaches.Add(new ClassCoach
        {
            ClassCoachId = Guid.NewGuid(),
            SessionId = sessionId,
            CoachId = coach.EmployeeId,
            AssignedAt = now,
            AssignedBy = actorUserId,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return SessionResult.Failure(
                SessionErrorCodes.ConcurrencyConflict,
                "The assignment could not be saved because the coach is already assigned.");
        }

        var response = await ToResponseAsync(session, cancellationToken);
        await auditWriter.TryWriteAsync(
            actorUserId,
            "AssignCoach",
            "ClassSession",
            session.SessionId,
            reason ?? "Coach assigned to the session.",
            ipAddress,
            before,
            JsonSerializer.Serialize(response),
            cancellationToken);

        return SessionResult.Success(response);
    }

    /// <summary>
    /// Shared guard for every change that only makes sense before a session runs:
    /// editing, rescheduling and coach replacement.
    /// </summary>
    private static SessionResult? GuardBeforeStart(ClassSession session, DateTime now)
    {
        if (session.Status == ScheduleRules.Cancelled)
        {
            return SessionResult.Failure(
                SessionErrorCodes.Cancelled,
                "A cancelled session cannot be changed.");
        }

        if (ScheduleRules.IsFinished(session.Status))
        {
            return SessionResult.Failure(
                SessionErrorCodes.Closed,
                "A session that already started or completed cannot be changed.");
        }

        if (ScheduleRules.HasStarted(session.StartAt, now))
        {
            return SessionResult.Failure(
                SessionErrorCodes.Closed,
                "A session that already started cannot be changed.");
        }

        return null;
    }

    /// <summary>
    /// Cancelling is a state rule, not a time rule: the centre may still cancel a session
    /// that has started but that nobody has opened for attendance yet. Once it is
    /// InProgress or Completed it is closed.
    /// </summary>
    private static SessionResult? GuardCancellable(ClassSession session)
    {
        if (session.Status == ScheduleRules.Cancelled)
        {
            return SessionResult.Failure(
                SessionErrorCodes.Cancelled,
                "The session is already cancelled.");
        }

        if (ScheduleRules.IsFinished(session.Status))
        {
            return SessionResult.Failure(
                SessionErrorCodes.Closed,
                "A session that already started or completed cannot be cancelled.");
        }

        return null;
    }

    private static bool TryResolveWindow(
        DateTime startAt,
        DateTime? requestedEnd,
        TimeSpan defaultDuration,
        out DateTime endAt)
    {
        endAt = requestedEnd ?? startAt.Add(defaultDuration);
        return endAt > startAt;
    }

    private async Task<List<string>> ConfirmedMemberUserIdsAsync(
        Guid sessionId,
        CancellationToken cancellationToken)
        => await (from booking in db.Bookings.AsNoTracking()
                  join member in db.Members.AsNoTracking() on booking.MemberId equals member.MemberId
                  where booking.SessionId == sessionId
                      && booking.Status == ScheduleRules.Confirmed
                      && member.UserId != null
                  select member.UserId!)
            .Distinct()
            .ToListAsync(cancellationToken);

    private async Task<Guid?> ResolveCoachIdAsync(string? actorUserId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return null;
        }

        var employee = await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.UserId == actorUserId, cancellationToken);

        return employee?.EmployeeId;
    }

    private async Task<SessionResponse> ToResponseAsync(
        ClassSession session,
        CancellationToken cancellationToken)
    {
        var sportClass = await db.Classes
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ClassId == session.ClassId, cancellationToken);

        var sport = sportClass is null
            ? null
            : await db.Activities
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    item => item.ActivityId == sportClass.SportId && item.ActivityType == SportType,
                    cancellationToken);

        var room = session.RoomId is { } roomId
            ? await db.Rooms.AsNoTracking().FirstOrDefaultAsync(item => item.RoomId == roomId, cancellationToken)
            : null;

        var coaches = await db.ClassCoaches
            .AsNoTracking()
            .Where(assignment => assignment.SessionId == session.SessionId && assignment.EndedAt == null)
            .Join(
                db.Employees,
                assignment => assignment.CoachId,
                employee => employee.EmployeeId,
                (assignment, employee) => new SessionCoachResponse
                {
                    ClassCoachId = assignment.ClassCoachId,
                    CoachId = assignment.CoachId,
                    EmployeeNumber = employee.EmployeeNumber,
                    FullName = employee.FullName,
                    AssignedAt = assignment.AssignedAt,
                })
            .ToListAsync(cancellationToken);

        return new SessionResponse
        {
            SessionId = session.SessionId,
            ClassId = session.ClassId,
            ClassNumber = sportClass?.ClassNumber ?? string.Empty,
            RegistrationType = sportClass?.RegistrationType ?? RegistrationTypes.Both,
            ClassName = sportClass?.ClassName ?? string.Empty,
            SportId = sportClass?.SportId ?? Guid.Empty,
            SportName = sport?.Name ?? string.Empty,
            StartAt = session.StartAt,
            EndAt = session.EndAt,
            Capacity = session.Capacity,
            BookedCount = await db.Bookings.CountAsync(
                booking => booking.SessionId == session.SessionId
                    && booking.Status == ScheduleRules.Confirmed,
                cancellationToken),
            Location = session.Location,
            RoomId = session.RoomId,
            RoomCode = room?.Code,
            RoomName = room?.Name,
            Status = session.Status,
            Notes = session.Notes,
            AttendanceLockedAt = session.AttendanceLockedAt,
            Coaches = coaches,
            CreatedAt = session.CreatedAt,
        };
    }

    private async Task<(Room? Room, SessionResult? Error)> ValidateRoomWindowAsync(
        Guid roomId,
        DateTime startAt,
        DateTime endAt,
        int capacity,
        Guid? excludedSessionId,
        CancellationToken cancellationToken)
    {
        if (!CentreTime.IsWithinWindow(startAt, endAt))
        {
            return (null, SessionResult.Failure(
                SessionErrorCodes.InvalidTime,
                $"Class sessions with a room must run between {CentreTime.OperatingStartHour:D2}:00 and {CentreTime.OperatingEndHour:D2}:00 Asia/Ho_Chi_Minh."));
        }

        var room = await db.Rooms
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.RoomId == roomId, cancellationToken);
        if (room is null)
        {
            return (null, SessionResult.Failure(SessionErrorCodes.RoomNotFound, "The room was not found."));
        }

        if (!room.IsActive)
        {
            return (null, SessionResult.Failure(SessionErrorCodes.RoomInactive, "The room is inactive and cannot be scheduled."));
        }

        if (capacity > room.Capacity)
        {
            return (null, SessionResult.Failure(
                SessionErrorCodes.RoomCapacityExceeded,
                $"Session capacity ({capacity}) cannot exceed the room capacity ({room.Capacity})."));
        }

        var hasRoomConflict = await db.ClassSessions.AnyAsync(
            other => other.RoomId == roomId
                && other.Status != ScheduleRules.Cancelled
                && (excludedSessionId == null || other.SessionId != excludedSessionId)
                && other.StartAt < endAt
                && other.EndAt > startAt,
            cancellationToken);

        if (hasRoomConflict)
        {
            return (null, SessionResult.Failure(
                SessionErrorCodes.RoomTimeConflict,
                "The room is already booked for another session in this time range."));
        }

        return (room, null);
    }

    private static SessionPageResponse EmptyPage(SessionQuery query) => new()
    {
        Page = query.Page,
        PageSize = query.PageSize,
        TotalCount = 0,
        TotalPages = 0,
    };

    private static IOrderedQueryable<ClassSession> ApplySort(
        IQueryable<ClassSession> sessions,
        string? sortBy,
        string? sortDirection)
    {
        var ascending = !string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        return sortBy?.ToLowerInvariant() switch
        {
            "createdat" => ascending
                ? sessions.OrderBy(session => session.CreatedAt)
                : sessions.OrderByDescending(session => session.CreatedAt),
            _ => ascending
                ? sessions.OrderBy(session => session.StartAt)
                : sessions.OrderByDescending(session => session.StartAt),
        };
    }
}
