using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Scheduling;

/// <summary>
/// Coach availability shared by class scheduling and PT booking: an employee may only
/// take work while active, holding the Coach role, and free in the requested interval.
/// </summary>
internal static class CoachAvailability
{
    public static async Task<string?> UnavailableReasonAsync(
        SportsCenterDbContext db,
        Employee coach,
        CancellationToken cancellationToken)
    {
        if (coach.Status != "Active")
        {
            return $"The coach is {coach.Status.ToLowerInvariant()} and cannot take new sessions.";
        }

        var account = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == coach.UserId)
            .Select(user => new { user.AccountStatus, user.LockoutEnd })
            .FirstOrDefaultAsync(cancellationToken);

        if (account is null
            || account.AccountStatus != "Active"
            || (account.LockoutEnd is { } until && until > DateTimeOffset.UtcNow))
        {
            return "The coach account is locked or inactive and cannot take new sessions.";
        }

        var hasCoachRole = await db.UserRoles
            .Where(link => link.UserId == coach.UserId)
            .Join(db.Roles, link => link.RoleId, role => role.Id, (link, role) => role.Name)
            .AnyAsync(name => name == BusinessRoles.Coach, cancellationToken);

        return hasCoachRole ? null : "The employee does not hold the Coach role.";
    }

    public static async Task<bool> HasConflictAsync(
        SportsCenterDbContext db,
        Guid coachId,
        DateTime startAt,
        DateTime endAt,
        Guid? excludedSessionId,
        CancellationToken cancellationToken)
    {
        var sessionConflict = await db.ClassCoaches
            .Where(assignment => assignment.CoachId == coachId
                && assignment.EndedAt == null
                && (excludedSessionId == null || assignment.SessionId != excludedSessionId))
            .Join(
                db.ClassSessions,
                assignment => assignment.SessionId,
                session => session.SessionId,
                (assignment, session) => session)
            .AnyAsync(
                session => session.Status != ScheduleRules.Cancelled
                    && session.StartAt < endAt
                    && session.EndAt > startAt,
                cancellationToken);

        if (sessionConflict)
        {
            return true;
        }

        return await db.PTSessions.AnyAsync(
            session => session.CoachId == coachId
                && (session.Status == ScheduleRules.Confirmed
                    || session.Status == ScheduleRules.InProgress)
                && session.StartAt < endAt
                && session.EndAt > startAt,
            cancellationToken);
    }
}
