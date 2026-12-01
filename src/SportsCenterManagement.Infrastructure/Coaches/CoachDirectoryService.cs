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

    public async Task<CoachAvailabilityResult> GetAvailabilityAsync(
        Guid coachId,
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken = default)
    {
        var coach = await FindCoachAsync(coachId, cancellationToken);
        if (coach is null)
        {
            return CoachAvailabilityResult.Failure(CoachErrorCodes.NotFound, "The coach was not found.");
        }

        if (NormalizeRange(from, to) is not var (start, end) range)
        {
            return CoachAvailabilityResult.Failure(
                CoachErrorCodes.ValidationError,
                $"The range must be positive and at most {MaxRangeDays} days.");
        }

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
        DateTime? to,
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

        if (NormalizeRange(from, to) is not var (start, end) range)
        {
            return CoachScheduleResult.Failure(
                CoachErrorCodes.ValidationError,
                $"The range must be positive and at most {MaxRangeDays} days.");
        }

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
