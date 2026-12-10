using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Notifications;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Notifications;

/// <summary>
/// NOTI read side of Chapter 16: every query is limited to the signed-in user's own rows.
/// Marking a notification read only touches the notification, never the business record it
/// points at.
/// </summary>
public sealed class NotificationService(
    SportsCenterDbContext db,
    NotificationPublisher publisher) : INotificationService
{
    public async Task<NotificationPageResponse> ListAsync(
        NotificationQuery query,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return new NotificationPageResponse { Page = page, PageSize = pageSize };
        }

        var rows = db.Messages
            .AsNoTracking()
            .Where(row => row.MessageType == "Notification" && row.RecipientUserId == actorUserId);

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            var type = NotificationTypes.All.FirstOrDefault(item =>
                string.Equals(item, query.Type.Trim(), StringComparison.OrdinalIgnoreCase));
            if (type is null)
            {
                return new NotificationPageResponse { Page = page, PageSize = pageSize };
            }

            rows = rows.Where(row => row.Category == type);
        }

        if (query.UnreadOnly)
        {
            rows = rows.Where(row => !row.IsRead);
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var unreadCount = await db.Messages
            .AsNoTracking()
            .CountAsync(
                row => row.MessageType == "Notification"
                    && row.RecipientUserId == actorUserId
                    && !row.IsRead,
                cancellationToken);

        var items = await rows
            .OrderByDescending(row => row.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new NotificationPageResponse
        {
            Items = items.Select(row => new NotificationResponse
            {
                NotificationId = row.MessageId,
                Type = row.Category ?? string.Empty,
                Title = row.Subject ?? string.Empty,
                Message = row.Body,
                RelatedEntityType = row.RelatedType,
                RelatedEntityId = row.RelatedId,
                IsRead = row.IsRead,
                CreatedAt = row.CreatedAt,
                ReadAt = row.ReadAt,
            }).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
            UnreadCount = unreadCount,
        };
    }

    public async Task<int> UnreadCountAsync(
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return 0;
        }

        return await db.Messages
            .AsNoTracking()
            .CountAsync(
                row => row.MessageType == "Notification"
                    && row.RecipientUserId == actorUserId
                    && !row.IsRead,
                cancellationToken);
    }

    public async Task<NotificationActionResult> MarkReadAsync(
        Guid notificationId,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return NotificationActionResult.Failure(
                NotificationErrorCodes.Forbidden,
                "You can only read your own notifications.");
        }

        var notification = await db.Messages.FirstOrDefaultAsync(
            row => row.MessageId == notificationId
                && row.MessageType == "Notification"
                && row.RecipientUserId == actorUserId,
            cancellationToken);

        if (notification is null)
        {
            var exists = await db.Messages
                .AsNoTracking()
                .AnyAsync(row => row.MessageId == notificationId && row.MessageType == "Notification", cancellationToken);

            return exists
                ? NotificationActionResult.Failure(
                    NotificationErrorCodes.Forbidden,
                    "You can only read your own notifications.")
                : NotificationActionResult.Failure(
                    NotificationErrorCodes.NotFound,
                    "The notification was not found.");
        }

        // Repeating the call keeps the first read moment; it never rewrites business data.
        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return NotificationActionResult.Success(await UnreadCountAsync(actorUserId, cancellationToken));
    }

    public async Task<NotificationActionResult> SendFromCoachAsync(
        SendCoachNotificationRequest request,
        Guid coachId,
        CancellationToken cancellationToken = default)
    {
        var message = request.Message?.Trim();
        if (string.IsNullOrWhiteSpace(message))
        {
            return NotificationActionResult.Failure(
                NotificationErrorCodes.ValidationError,
                "Message is required.");
        }

        var member = await db.Members
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.MemberId == request.MemberId, cancellationToken);
        if (member is null)
        {
            return NotificationActionResult.Failure(
                NotificationErrorCodes.NotFound,
                "The member was not found.");
        }

        if (request.WorkoutPlanId is { } planId)
        {
            var plan = await db.WorkoutPlans
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.WorkoutPlanId == planId, cancellationToken);
            if (plan is null)
            {
                return NotificationActionResult.Failure(
                    NotificationErrorCodes.NotFound,
                    "The workout plan was not found.");
            }

            if (plan.CoachId != coachId || plan.MemberId != member.MemberId)
            {
                return NotificationActionResult.Failure(
                    NotificationErrorCodes.Forbidden,
                    "The workout plan is not assigned to this coach and member.");
            }

        }
        else
        {
            var assigned = await db.PTSessions.AnyAsync(session =>
                    session.CoachId == coachId
                    && session.MemberId == member.MemberId
                    && session.Status != "Cancelled",
                cancellationToken)
                || await db.WorkoutPlans.AnyAsync(plan =>
                    plan.CoachId == coachId
                    && plan.MemberId == member.MemberId
                    && plan.Status != "Archived",
                    cancellationToken)
                || await (from booking in db.Bookings
                          join classCoach in db.ClassCoaches on booking.SessionId equals classCoach.SessionId
                          where booking.MemberId == member.MemberId
                              && booking.Status == "Confirmed"
                              && classCoach.CoachId == coachId
                              && classCoach.EndedAt == null
                          select booking.BookingId).AnyAsync(cancellationToken);

            if (!assigned)
            {
                return NotificationActionResult.Failure(
                    NotificationErrorCodes.Forbidden,
                    "The member is not assigned to this coach.");
            }

        }

        var title = string.IsNullOrWhiteSpace(request.Title)
            ? "Coach message"
            : request.Title.Trim();

        // A coach message is a chat message, not a one-off event: it must be
        // stored every time even when the same coach writes to the same member.
        // RelatedId stays null so the event uniqueness index does not collapse
        // the second message.
        var published = await publisher.PublishAsync(
            member.UserId,
            NotificationTypes.CoachMessage,
            title,
            message,
            "Member",
            null,
            cancellationToken);

        return published
            ? NotificationActionResult.Success(await UnreadCountAsync(member.UserId, cancellationToken))
            : NotificationActionResult.Success(await UnreadCountAsync(member.UserId, cancellationToken));
    }

    public async Task<NotificationActionResult> MarkAllReadAsync(
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
        {
            return NotificationActionResult.Failure(
                NotificationErrorCodes.Forbidden,
                "You can only read your own notifications.");
        }

        var unread = await db.Messages
            .Where(row => row.MessageType == "Notification"
                && row.RecipientUserId == actorUserId
                && !row.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count > 0)
        {
            var now = DateTime.UtcNow;
            foreach (var notification in unread)
            {
                notification.IsRead = true;
                notification.ReadAt = now;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return NotificationActionResult.Success(0);
    }
}
