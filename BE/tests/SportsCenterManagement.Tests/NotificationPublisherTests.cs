using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Identity;
using SportsCenterManagement.Infrastructure.Notifications;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class NotificationPublisherTests
{
    [Fact]
    public async Task PublishingTheSameEventTwiceKeepsOneRow()
    {
        await using var provider = BuildProvider();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        db.Users.Add(new ApplicationUser
        {
            Id = "notification-user",
            UserName = "notification@example.test",
            Email = "notification@example.test",
        });
        await db.SaveChangesAsync();

        var publisher = provider.GetRequiredService<NotificationPublisher>();
        var bookingId = Guid.NewGuid();

        var first = await publisher.PublishAsync(
            "notification-user",
            NotificationTypes.BookingConfirmed,
            "Class booking confirmed",
            "Booking BK-1 is confirmed.",
            "Booking",
            bookingId);
        var retry = await publisher.PublishAsync(
            "notification-user",
            NotificationTypes.BookingConfirmed,
            "Class booking confirmed",
            "Booking BK-1 is confirmed.",
            "Booking",
            bookingId);
        var otherRecipient = await publisher.PublishAsync(
            "notification-user",
            NotificationTypes.MembershipExpired,
            "Membership expired",
            "Membership MBR-1 expired.",
            "Membership",
            Guid.NewGuid());

        Assert.True(first);
        Assert.False(retry);
        Assert.True(otherRecipient);
        Assert.Equal(2, await db.Messages.CountAsync());

        var stored = await db.Messages.AsNoTracking()
            .SingleAsync(row => row.Category == NotificationTypes.BookingConfirmed);
        Assert.Equal("notification-user", stored.RecipientUserId);
        Assert.Equal("Booking", stored.RelatedType);
        Assert.Equal(bookingId, stored.RelatedId);
        Assert.False(stored.IsRead);
        Assert.Null(stored.ReadAt);
    }

    [Fact]
    public async Task ANotificationWithoutARecipientIsSkippedInsteadOfFailingTheCaller()
    {
        await using var provider = BuildProvider();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var publisher = provider.GetRequiredService<NotificationPublisher>();

        var published = await publisher.TryPublishAsync(
            null,
            NotificationTypes.PaymentSucceeded,
            "Payment received",
            "A payment was received.",
            "Payment",
            Guid.NewGuid());

        Assert.False(published);
        Assert.Equal(0, await db.Messages.CountAsync());
    }

    [Fact]
    public async Task TwoCoachMessagesToTheSameMemberAreBothStored()
    {
        await using var provider = BuildProvider();
        var db = provider.GetRequiredService<SportsCenterDbContext>();
        var recipientUserId = "coach-message-recipient";
        db.Users.Add(new ApplicationUser
        {
            Id = recipientUserId,
            UserName = "recipient@example.test",
            Email = "recipient@example.test",
        });
        var coachId = Guid.NewGuid();
        var member = new Member
        {
            MemberId = Guid.NewGuid(),
            MemberNumber = "MB-REG-1",
            UserId = recipientUserId,
            FullName = "Synthetic Member",
            PhoneNumber = "0900000000",
            Status = "Active",
            CreatedAt = DateTime.UtcNow,
        };
        db.Members.Add(member);
        db.PTSessions.Add(new PTSession
        {
            PTSessionId = Guid.NewGuid(),
            PTNumber = "PT-REG-1",
            MemberId = member.MemberId,
            CoachId = coachId,
            MembershipId = Guid.NewGuid(),
            StartAt = DateTime.UtcNow.AddDays(1),
            EndAt = DateTime.UtcNow.AddDays(1).AddHours(1),
            Status = "Confirmed",
            BookedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var service = provider.GetRequiredService<INotificationService>();
        var request = new SendCoachNotificationRequest
        {
            MemberId = member.MemberId,
            Title = "Training note",
            Message = "Keep the same pace this week.",
        };

        var first = await service.SendFromCoachAsync(request, coachId);
        var second = await service.SendFromCoachAsync(request, coachId);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        var messages = await db.Messages.AsNoTracking()
            .Where(row => row.Category == NotificationTypes.CoachMessage)
            .ToListAsync();
        Assert.Equal(2, messages.Count);
        Assert.All(messages, row => Assert.Null(row.RelatedId));
        Assert.All(messages, row => Assert.Equal(recipientUserId, row.RecipientUserId));
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseInMemoryDatabase(Guid.NewGuid().ToString("N")));
        services.AddScoped<NotificationPublisher>();
        services.AddScoped<INotificationService, NotificationService>();
        return services.BuildServiceProvider();
    }
}
