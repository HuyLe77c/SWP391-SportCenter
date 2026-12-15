using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Plans;
using SportsCenterManagement.Infrastructure.Scheduling;

namespace SportsCenterManagement.Infrastructure.Memberships;

// Cash and SePay callers hold the scheduling lock and own the transaction.
internal static class MembershipUpgrade
{
    public static bool RequiresConfirmation(Membership source, Plan target) =>
        source.Status == "Active" && source.PlanId != target.PlanId;

    // With no replacement this only checks eligibility before creating the payment.
    public static async Task<string?> PrepareAsync(SportsCenterDbContext db, Membership source,
        Guid planId, string benefitsJson, DateTime now, DateTime endAt,
        CancellationToken ct, Membership? replacement = null)
    {
        if (source.Status != "Active" || source.StartAt > now || source.EndAt <= now ||
            source.PlanId == planId ||
            !await db.Plans.AnyAsync(target => target.PlanId == planId &&
                db.Plans.Any(current => current.PlanId == source.PlanId && current.Priority < target.Priority), ct) ||
            await db.Memberships.AnyAsync(m => m.MemberId == source.MemberId && m.Status == "Scheduled", ct))
            return "The active plan cannot be upgraded to this plan.";

        var groups = await (from booking in db.Bookings
                            join session in db.ClassSessions on booking.SessionId equals session.SessionId
                            join course in db.Classes on session.ClassId equals course.ClassId
                            where booking.MembershipId == source.MembershipId &&
                                  booking.Status == ScheduleRules.Confirmed && session.EndAt > now &&
                                  session.Status != ScheduleRules.Cancelled
                            select new { Booking = booking, session.StartAt, course.SportId }).ToListAsync(ct);
        var personal = await db.PTSessions.Where(p => p.MembershipId == source.MembershipId &&
            p.Status == ScheduleRules.Confirmed && p.EndAt > now).ToListAsync(ct);
        var benefits = PlanService.ParseBenefits(benefitsJson);
        bool Covers(string type, int count)
        {
            var benefit = MembershipAccess.FindBenefit(benefits, type);
            if (count == 0 || benefit?.IsUnlimited == true) return true;
            if (type == MembershipUsage.GroupClassBenefit && benefit?.WeeklyLimit is int limit)
                return (benefit.Value is null || benefit.Value >= count) &&
                    groups.GroupBy(g => MembershipUsage.WeekStart(g.StartAt)).All(g => g.Count() <= limit);
            return (benefit?.Value ?? 0) >= count;
        }
        if (groups.Any(g => g.StartAt > endAt) || personal.Any(p => p.StartAt > endAt) ||
            !Covers(MembershipUsage.GroupClassBenefit, groups.Count) ||
            !Covers(MembershipUsage.PersonalTrainingBenefit, personal.Count))
            return "The new membership cannot cover all outstanding bookings.";
        foreach (var sportId in groups.Select(g => g.SportId).Distinct())
            if (!await MembershipAccess.CoversSportAsync(db, benefits, sportId, ct))
                return "The new membership does not cover a booked sport.";

        if (replacement is null) return null;
        source.Status = "Cancelled";
        source.CancelledAt = now;
        source.CancellationReason = $"Upgraded to {replacement.MembershipNumber}";
        // Release the filtered unique index before inserting the new Active row.
        if (db.Database.IsRelational())
        {
            if (db.Database.CurrentTransaction is null)
                throw new InvalidOperationException("An upgrade requires a transaction.");
            await db.SaveChangesAsync(ct);
        }
        foreach (var group in groups) group.Booking.MembershipId = replacement.MembershipId;
        foreach (var session in personal) session.MembershipId = replacement.MembershipId;
        return null;
    }
}
