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
