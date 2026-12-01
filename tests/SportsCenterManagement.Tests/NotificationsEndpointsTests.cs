using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class NotificationsEndpointsTests
{
    [Fact]
    public async Task NotificationsAreScopedToTheRecipient()
    {
        using var factory = TestApiFactory.Create();
        var memberUser = await TestApiFactory.CreateUserAsync(factory, "notif-member@example.test", "Member");
        await TestApiFactory.CreateUserAsync(factory, "notif-manager@example.test", "CenterManager");
        await TestApiFactory.CreateMemberAsync(factory, memberUser.Id, "Nguyen Van A");

        var bookingNotification = NewNotification(
            memberUser.Id,
            NotificationTypes.BookingConfirmed,
            "Class booking confirmed",
            "Your class booking is confirmed.",
            "Booking",
            Guid.NewGuid());
        var paymentNotification = NewNotification(
            memberUser.Id,
            NotificationTypes.PaymentSucceeded,
            "Payment received",
            "Your payment was received.",
            "Payment",
            Guid.NewGuid());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            db.Messages.AddRange(bookingNotification, paymentNotification);
            await db.SaveChangesAsync();
        }

        using var member = await TestApiFactory.ClientForAsync(
            factory,
            "notif-member@example.test",
            TestApiFactory.Password);
        using var manager = await TestApiFactory.ClientForAsync(
            factory,
            "notif-manager@example.test",
            TestApiFactory.Password);

        var page = await member.GetFromJsonAsync<NotificationPageResponse>("/api/v1/notifications");
        var managerPage = await manager.GetFromJsonAsync<NotificationPageResponse>("/api/v1/notifications");
        var unread = await member.GetFromJsonAsync<int>("/api/v1/notifications/unread-count");

        Assert.Equal(2, page!.TotalCount);
        Assert.Equal(2, page.UnreadCount);
        Assert.All(page.Items, item => Assert.False(item.IsRead));
        Assert.Equal(0, managerPage!.TotalCount);
        Assert.Equal(2, unread);

        var read = await member.PostAsync($"/api/v1/notifications/{bookingNotification.MessageId}/read", null);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        var unreadOnly = await member.GetFromJsonAsync<NotificationPageResponse>(
            "/api/v1/notifications?unreadOnly=true");
        Assert.Equal(1, unreadOnly!.TotalCount);
        Assert.Equal(1, unreadOnly.UnreadCount);
        Assert.Equal(paymentNotification.MessageId, Assert.Single(unreadOnly.Items).NotificationId);

        // Reading another user's notification is refused and does not change it.
        var foreign = await manager.PostAsync($"/api/v1/notifications/{paymentNotification.MessageId}/read", null);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);

        var readAll = await member.PostAsync("/api/v1/notifications/read-all", null);
        Assert.Equal(HttpStatusCode.OK, readAll.StatusCode);
        Assert.Equal(0, await member.GetFromJsonAsync<int>("/api/v1/notifications/unread-count"));

        var invalidFilter = await member.GetAsync("/api/v1/notifications?type=NOTI-999");
        Assert.Equal(HttpStatusCode.BadRequest, invalidFilter.StatusCode);

        var missing = await member.PostAsync($"/api/v1/notifications/{Guid.NewGuid()}/read", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private static Message NewNotification(
        string userId,
        string type,
        string title,
        string body,
        string relatedType,
        Guid relatedId) => new()
    {
        MessageId = Guid.NewGuid(),
        MessageType = "Notification",
        RecipientUserId = userId,
        Category = type,
        Subject = title,
        Body = body,
        RelatedType = relatedType,
        RelatedId = relatedId,
        IsRead = false,
        CreatedAt = DateTime.UtcNow,
    };
}
