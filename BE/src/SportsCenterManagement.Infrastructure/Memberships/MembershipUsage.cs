using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Memberships;

/// <summary>
/// Counts how much of a limited membership benefit is already committed. One place serves
/// booking, entitlement and PT scheduling so the three cannot disagree: cancelled bookings,
/// cancelled sessions and sessions the centre cancelled do not use the allowance, which gives
/// the Reserve/Release effect without duplicating the 19.8 credit ledger.
/// </summary>
internal static class MembershipUsage
{
    public const string GroupClassBenefit = "GroupClass";
    public const string PersonalTrainingBenefit = "PersonalTraining";

    internal static DateOnly WeekStart(DateTime utc)
    {
        var day = CentreTime.LocalDate(utc);
        return day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
    }

    // Caller holds the scheduling mutation lock until commit. Count by session time,
    // including reservations on either side of a calendar month/year boundary.
    internal static async Task<bool> FitsWeeksAsync(SportsCenterDbContext db, Guid membershipId,
        IEnumerable<DateTime> requested, int limit, CancellationToken ct, Guid? replacing = null)
    {
        var weeks = requested.GroupBy(WeekStart).ToDictionary(g => g.Key, g => g.Count());
        if (weeks.Values.Any(count => count > limit)) return false;
        var lower = CentreTime.LocalDayStartUtc(weeks.Keys.Min());
        var until = CentreTime.LocalDayStartUtc(weeks.Keys.Max().AddDays(7));
        var starts = await (from b in db.Bookings.AsNoTracking()
                            join s in db.ClassSessions on b.SessionId equals s.SessionId
                            where b.MembershipId == membershipId && b.Status == ScheduleRules.Confirmed
                                && s.Status != ScheduleRules.Cancelled && s.SessionId != replacing
                                && s.StartAt >= lower && s.StartAt < until
                            select s.StartAt).ToListAsync(ct);
        return starts.GroupBy(WeekStart).All(g => !weeks.TryGetValue(g.Key, out var needed) ||
            g.Count() + needed <= limit);
    }

    public static async Task<int> CommittedAsync(
        SportsCenterDbContext db,
        Guid membershipId,
        string benefitType,
        CancellationToken cancellationToken)
    {
        if (string.Equals(benefitType, GroupClassBenefit, StringComparison.OrdinalIgnoreCase))
        {
            return await (from booking in db.Bookings.AsNoTracking()
                          join session in db.ClassSessions.AsNoTracking()
                              on booking.SessionId equals session.SessionId
                          where booking.MembershipId == membershipId
                              && booking.Status == ScheduleRules.Confirmed
                              && session.Status != ScheduleRules.Cancelled
                          select booking.BookingId)
                .CountAsync(cancellationToken);
        }

        if (string.Equals(benefitType, PersonalTrainingBenefit, StringComparison.OrdinalIgnoreCase))
        {
            return await db.PTSessions
                .AsNoTracking()
                .CountAsync(
                    session => session.MembershipId == membershipId
                        && session.Status != ScheduleRules.Cancelled,
                    cancellationToken);
        }

        return 0;
    }
}
