using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Bookings;
namespace SportsCenterManagement.Tests;
public sealed partial class SqlServerSpecificationTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public async Task WeeklyLimitOneReservesOnlyOneSeat(int run)
    {
        Assert.InRange(run, 1, 10);
        var data = await SeedSchedulingAsync(4);
        await using var db = Context();
        var ms = await db.Memberships.SingleAsync(x=>x.MembershipId==data.Membership);
        ms.BenefitsAtPurchaseJson = """[{"type":"GroupClass","isUnlimited":false,"weeklyLimit":1,"value":4,"unit":"sessions","description":"Tối đa 1 lớp/tuần"}]""";
        await db.SaveChangesAsync();
        var friday = data.Start.AddDays((5 - (int)data.Start.DayOfWeek + 7) % 7);
        for (var i=0;i<2;i++){
            var s = await db.ClassSessions.SingleAsync(x=>x.SessionId==data.Sessions[i]);
            s.StartAt=friday.AddDays(i);
            s.EndAt=s.StartAt.AddHours(1);
        }
        await db.SaveChangesAsync();
        async Task<bool> Reserve(Guid id)
        {
            await using var serviceDb = Context();
            var result = await Bookings(serviceDb).CreateAsync(
                new CreateBookingRequest { SessionId = id, MembershipId = data.Membership },
                new BookingActor(data.UserId, false), null);
            return result.Succeeded;
        }
        var results = await Task.WhenAll(data.Sessions.Select(Reserve));
        Assert.Single(results, ok => ok);
        Assert.Equal(1, await db.Bookings.CountAsync(x=>x.MembershipId==data.Membership && x.Status=="Confirmed"));
    }

    [Theory]
    [InlineData("sunday")]
    [InlineData("month")]
    [InlineData("year")]
    [InlineData("fifth")]
    [InlineData("cancel")]
    public async Task WeeklyOnlySnapshotUsesLocalSessionWeek(string boundary)
    {
        var data = await SeedSchedulingAsync(4);
        await using var db = Context();
        var ms = await db.Memberships.SingleAsync(x => x.MembershipId == data.Membership);
        ms.BenefitsAtPurchaseJson = """[{"type":"GroupClass","isUnlimited":false,"weeklyLimit":1}]""";
        // The mutable plan deliberately has no classes. Only the purchased snapshot counts.
        var monday = data.Start.Date.AddDays((8 - (int)data.Start.DayOfWeek) % 7);
        var first = monday.AddHours(2);
        var second = first.AddDays(1);
        if (boundary == "sunday")
        {
            first = monday.AddDays(6).AddHours(15); // Sunday 22:00 ICT
            second = first.AddHours(2);             // Monday 00:00 ICT
        }
        if (boundary is "month" or "year")
        {
            second = new DateTime(monday.Year + 1, 1, 1, 2, 0, 0, DateTimeKind.Utc);
            while (second.DayOfWeek == DayOfWeek.Monday)
                second = boundary == "year" ? second.AddYears(1) : second.AddMonths(1);
            if (boundary == "month")
            {
                do { second = second.AddMonths(1); } while (second.DayOfWeek == DayOfWeek.Monday);
            }
            first = second.AddDays(-1);
        }
        if (boundary == "fifth")
        {
            while (first.Day > 3 || first.AddDays(28).Month != first.Month)
                first = first.AddDays(7);
            second = first.AddDays(28);
        }
        ms.EndAt = second.AddDays(1);
        for (var i = 0; i < 2; i++)
        {
            var session = await db.ClassSessions.SingleAsync(x => x.SessionId == data.Sessions[i]);
            session.StartAt = i == 0 ? first : second;
            session.EndAt = session.StartAt.AddHours(1);
        }
        await db.SaveChangesAsync();
        var actor = new BookingActor(data.UserId, false);
        async Task<bool> Reserve(int index)
        {
            await using var context = Context();
            var result = await Bookings(context).CreateAsync(
                new CreateBookingRequest { SessionId = data.Sessions[index], MembershipId = data.Membership },
                actor, null);
            return result.Succeeded;
        }
        Assert.True(await Reserve(0));
        Assert.Equal(boundary is "sunday" or "fifth", await Reserve(1));
        if (boundary == "cancel")
        {
            var booking = await db.Bookings.SingleAsync(x => x.MembershipId == data.Membership);
            await using var context = Context();
            var cancelled = await Bookings(context).CancelAsync(booking.BookingId,
                new CancelBookingRequest { Reason = "QA" }, actor, null);
            Assert.True(cancelled.Succeeded);
            Assert.True(await Reserve(1));
        }
    }
}
