using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Coaches;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Coaches;

/// <summary>
/// Chapter 20.5.3 coach endpoints. Coaches are employees holding the Coach role; their
/// availability is the shifting sessions they already work, so the frontend can subtract it
/// from the centre's opening hours without a second schedule source.
/// </summary>
public sealed class CoachDirectoryService(SportsCenterDbContext db) : ICoachDirectoryService
{
    private const int MaxRangeDays = 31;

    public async Task<CoachPageResponse> ListAsync(
        string? search,
        int page,
        int pageSize,
        bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var safePage = page < 1 ? 1 : page;
        var safePageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        var coachUserIds = db.UserRoles
            .Join(db.Roles, link => link.RoleId, role => role.Id, (link, role) => new { link.UserId, role.Name })
            .Where(item => item.Name == BusinessRoles.Coach)
            .Select(item => item.UserId);

        var coaches = db.Employees
            .AsNoTracking()
            .Where(employee => employee.Status == "Active" && coachUserIds.Contains(employee.UserId));

        if (!isStaff)
        {
            coaches = coaches.Where(employee => employee.IsPublic);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            coaches = coaches.Where(employee =>
                employee.FullName.Contains(term)
                || (employee.Specialization != null && employee.Specialization.Contains(term)));
        }

        var totalCount = await coaches.CountAsync(cancellationToken);
        var items = await coaches
            .OrderBy(employee => employee.FullName)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(employee => ToResponse(employee))
            .ToListAsync(cancellationToken);

        return new CoachPageResponse
        {
            Items = items,
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)safePageSize),
        };
    }

    public async Task<CoachStudentPageResponse> GetStudentsAsync(
        Guid coachId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = page < 1 ? 1 : page;
        var safePageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        var classBookings = await (
                from booking in db.Bookings.AsNoTracking()
                join session in db.ClassSessions.AsNoTracking() on booking.SessionId equals session.SessionId
                join assignment in db.ClassCoaches.AsNoTracking() on session.SessionId equals assignment.SessionId
                where assignment.CoachId == coachId
                    && assignment.EndedAt == null
                    && booking.Status == "Confirmed"
                    && session.Status != ScheduleRules.Cancelled
                select new { booking.BookingId, booking.MemberId, session.StartAt })
            .ToListAsync(cancellationToken);

        var ptMembers = await db.PTSessions
            .AsNoTracking()
            .Where(session => session.CoachId == coachId && session.Status != ScheduleRules.Cancelled)
            .Select(session => new { session.MemberId, session.StartAt })
            .ToListAsync(cancellationToken);

        var bookingIds = classBookings.Select(item => item.BookingId).ToList();
        var attendedBookingIds = bookingIds.Count == 0
            ? []
            : await db.Attendances
                .AsNoTracking()
                .Where(attendance => attendance.BookingId.HasValue
                    && bookingIds.Contains(attendance.BookingId.Value)
                    && (attendance.Status == "Present" || attendance.Status == "Late"))
                .Select(attendance => attendance.BookingId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken);

        var attended = attendedBookingIds.ToHashSet();

        var stats = new Dictionary<Guid, (int SessionCount, int AttendedCount, DateTime LastSessionAt)>();

        foreach (var group in classBookings.GroupBy(item => item.MemberId))
        {
            stats[group.Key] = (
                group.Count(),
                group.Count(item => attended.Contains(item.BookingId)),
                group.Max(item => item.StartAt));
        }

        foreach (var ptMember in ptMembers)
        {
            if (stats.TryGetValue(ptMember.MemberId, out var existing))
            {
                stats[ptMember.MemberId] = (
                    existing.SessionCount + 1,
                    existing.AttendedCount,
                    existing.LastSessionAt > ptMember.StartAt ? existing.LastSessionAt : ptMember.StartAt);
                continue;
            }

            stats[ptMember.MemberId] = (1, 0, ptMember.StartAt);
        }

        var memberIds = stats.Keys.ToList();
        if (memberIds.Count == 0)
        {
            return new CoachStudentPageResponse
            {
                Items = [],
                Page = safePage,
                PageSize = safePageSize,
                TotalCount = 0,
                TotalPages = 0,
            };
        }

        var members = db.Members
            .AsNoTracking()
            .Where(member => memberIds.Contains(member.MemberId));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            members = members.Where(member =>
                member.FullName.Contains(term)
                || member.PhoneNumber.Contains(term)
                || member.MemberNumber.Contains(term));
        }

        var matched = await members.ToListAsync(cancellationToken);
        var activePlans = await db.WorkoutPlans
            .AsNoTracking()
            .Where(plan => plan.CoachId == coachId
                && plan.Status == "Active"
                && memberIds.Contains(plan.MemberId))
            .GroupBy(plan => plan.MemberId)
            .Select(group => new { MemberId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.MemberId, item => item.Count, cancellationToken);

        var totalCount = matched.Count;
        var items = matched
            .OrderByDescending(member => stats[member.MemberId].LastSessionAt)
            .ThenBy(member => member.FullName)
            .ThenBy(member => member.FullName)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(member => new CoachStudentResponse
            {
                MemberId = member.MemberId,
                FullName = member.FullName,
                PhoneNumber = member.PhoneNumber,
                Email = member.Email,
                Status = member.Status,
                SessionCount = stats[member.MemberId].SessionCount,
                AttendedCount = stats[member.MemberId].AttendedCount,
                LastSessionAt = stats[member.MemberId].LastSessionAt,
                ActivePlanCount = activePlans.GetValueOrDefault(member.MemberId),
            })
            .ToList();

        return new CoachStudentPageResponse
        {
            Items = items,
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)safePageSize),
        };
    }

    public async Task<CoachAvailabilityResult> GetAvailabilityAsync(
        Guid coachId,
        DateTime? from,
        DateTime? toUtc,
        CancellationToken cancellationToken = default)
    {
        var coach = await FindCoachAsync(coachId, cancellationToken);
        if (coach is null)
        {
            return CoachAvailabilityResult.Failure(CoachErrorCodes.NotFound, "The coach was not found.");
        }

        var range = NormalizeRange(from, toUtc);
        if (range is null)
        {
            return CoachAvailabilityResult.Failure(
                CoachErrorCodes.ValidationError,
                $"The range must be positive and at most {MaxRangeDays} days.");
        }

        var (start, end) = range.Value;
        var busy = await BusyIntervalsAsync(coachId, start, end, cancellationToken);

        return CoachAvailabilityResult.Success(new CoachAvailabilityResponse
        {
            CoachId = coachId,
            From = start,
            To = end,
            Busy = busy,
        });
    }

    public async Task<CoachScheduleResult> GetScheduleAsync(
        Guid coachId,
        DateTime? from,
        DateTime? toUtc,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default)
    {
        var coach = await FindCoachAsync(coachId, cancellationToken);
        if (coach is null)
        {
            return CoachScheduleResult.Failure(CoachErrorCodes.NotFound, "The coach was not found.");
        }

        var isOwnSchedule = !string.IsNullOrEmpty(actorUserId) && coach.UserId == actorUserId;
        if (!isStaff && !isOwnSchedule)
        {
            return CoachScheduleResult.Failure(
                CoachErrorCodes.Forbidden,
                "A coach can only read their own schedule.");
        }

        var range = NormalizeRange(from, toUtc);
        if (range is null)
        {
            return CoachScheduleResult.Failure(
                CoachErrorCodes.ValidationError,
                $"The range must be positive and at most {MaxRangeDays} days.");
        }

        var (start, end) = range.Value;

        var classes = await (
                from assignment in db.ClassCoaches.AsNoTracking()
                join session in db.ClassSessions.AsNoTracking() on assignment.SessionId equals session.SessionId
                join sportClass in db.Classes.AsNoTracking() on session.ClassId equals sportClass.ClassId
                where assignment.CoachId == coachId
                    && assignment.EndedAt == null
                    && session.Status != ScheduleRules.Cancelled
                    && session.StartAt < end
                    && session.EndAt > start
                select new CoachScheduleItem
                {
                    Kind = "ClassSession",
                    ReferenceId = session.SessionId,
                    Title = sportClass.ClassName,
                    Status = session.Status,
                    StartAt = session.StartAt,
                    EndAt = session.EndAt,
                    Location = session.Location,
                })
            .ToListAsync(cancellationToken);

        var ptSessions = await (
                from session in db.PTSessions.AsNoTracking()
                join member in db.Members.AsNoTracking() on session.MemberId equals member.MemberId
                where session.CoachId == coachId
                    && session.Status != ScheduleRules.Cancelled
                    && session.StartAt < end
                    && session.EndAt > start
                select new CoachScheduleItem
                {
                    Kind = "PTSession",
                    ReferenceId = session.PTSessionId,
                    Title = member.FullName,
                    Status = session.Status,
                    StartAt = session.StartAt,
                    EndAt = session.EndAt,
                    Location = session.Location,
                })
            .ToListAsync(cancellationToken);

        return CoachScheduleResult.Success(new CoachScheduleResponse
        {
            CoachId = coachId,
            From = start,
            To = end,
            Items = classes.Concat(ptSessions).OrderBy(item => item.StartAt).ToList(),
        });
    }

    private static (DateTime Start, DateTime End)? NormalizeRange(DateTime? from, DateTime? to)
    {
        var start = AsUtc(from ?? DateTime.UtcNow);
        var end = AsUtc(to ?? start.AddDays(7));
        if (end <= start || end - start > TimeSpan.FromDays(MaxRangeDays))
        {
            return null;
        }

        return (start, end);
    }

    private static DateTime AsUtc(DateTime value)
        => value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private async Task<Employee?> FindCoachAsync(Guid coachId, CancellationToken cancellationToken)
    {
        var coach = await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(
                employee => employee.EmployeeId == coachId && employee.Status == "Active",
                cancellationToken);
        if (coach is null)
        {
            return null;
        }

        var holdsCoachRole = await db.UserRoles
            .Where(link => link.UserId == coach.UserId)
            .Join(db.Roles, link => link.RoleId, role => role.Id, (link, role) => role.Name)
            .AnyAsync(name => name == BusinessRoles.Coach, cancellationToken);

        return holdsCoachRole ? coach : null;
    }

    private async Task<List<CoachBusyInterval>> BusyIntervalsAsync(
        Guid coachId,
        DateTime start,
        DateTime end,
        CancellationToken cancellationToken)
    {
        var classes = await (
                from assignment in db.ClassCoaches.AsNoTracking()
                join session in db.ClassSessions.AsNoTracking() on assignment.SessionId equals session.SessionId
                where assignment.CoachId == coachId
                    && assignment.EndedAt == null
                    && session.Status != ScheduleRules.Cancelled
                    && session.StartAt < end
                    && session.EndAt > start
                select new CoachBusyInterval
                {
                    Kind = "ClassSession",
                    ReferenceId = session.SessionId,
                    StartAt = session.StartAt,
                    EndAt = session.EndAt,
                })
            .ToListAsync(cancellationToken);

        var ptSessions = await db.PTSessions
            .AsNoTracking()
            .Where(session => session.CoachId == coachId
                && (session.Status == ScheduleRules.Confirmed || session.Status == ScheduleRules.InProgress)
                && session.StartAt < end
                && session.EndAt > start)
            .Select(session => new CoachBusyInterval
            {
                Kind = "PTSession",
                ReferenceId = session.PTSessionId,
                StartAt = session.StartAt,
                EndAt = session.EndAt,
            })
            .ToListAsync(cancellationToken);

        return classes.Concat(ptSessions).OrderBy(item => item.StartAt).ToList();
    }

    private static CoachResponse ToResponse(Employee employee) => new()
    {
        CoachId = employee.EmployeeId,
        FullName = employee.FullName,
        Specialization = employee.Specialization,
        Biography = employee.Biography,
        YearsOfExperience = employee.YearsOfExperience,
        Certification = employee.Certification,
        IsPublic = employee.IsPublic,
    };
}
