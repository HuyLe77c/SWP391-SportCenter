using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Notifications;

/// <summary>
/// Chapter 16, section 16.1. A single place that writes a notification row for a business
/// event. The caller supplies the recipient and the related business object; the same
/// (recipient, type, related object) combination is never written twice, so a retried
/// request or a repeated background run does not duplicate the message.
/// </summary>
public sealed partial class NotificationPublisher(
    SportsCenterDbContext db,
    ILogger<NotificationPublisher> logger)
{
    /// <summary>
    /// Notification failures must not turn a completed business action into an error, so the
    /// caller uses this wrapper around <see cref="PublishAsync"/>.
    /// </summary>
    public async Task<bool> TryPublishAsync(
        string? recipientUserId,
        string type,
        string title,
        string message,
        string relatedType,
        Guid? relatedId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await PublishAsync(
                recipientUserId,
                type,
                title,
                message,
                relatedType,
                relatedId,
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailure(logger, type, exception);
            return false;
        }
    }

    public async Task<bool> PublishAsync(
        string? recipientUserId,
        string type,
        string title,
        string message,
        string relatedType,
        Guid? relatedId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(recipientUserId))
        {
            return false;
        }

        // A null related id marks a repeatable message (for example a coach chat
        // message). SQL compares "RelatedId IS NULL" for every null row, so the
        // dedup query would swallow the second message; only dedup real events.
        if (relatedId is { } eventId)
        {
            var alreadySent = await db.Messages
                .AsNoTracking()
                .AnyAsync(
                    row => row.MessageType == "Notification"
                        && row.RecipientUserId == recipientUserId
                        && row.Category == type
                        && row.RelatedType == relatedType
                        && row.RelatedId == eventId,
                    cancellationToken);

            if (alreadySent)
            {
                return false;
            }
        }

        var notification = new Message
        {
            MessageId = Guid.NewGuid(),
            MessageType = "Notification",
            RecipientUserId = recipientUserId,
            Category = type,
            Subject = title.Length > 200 ? title[..200] : title,
            Body = message,
            RelatedType = relatedType,
            RelatedId = relatedId,
            IsRead = false,
            CreatedAt = DateTime.UtcNow,
        };
        db.Messages.Add(notification);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 } sql
            && sql.Message.Contains("UX_Notification_Event", StringComparison.Ordinal))
        {
            db.Entry(notification).State = EntityState.Detached;
            return false;
        }
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not write the {Type} notification.")]
    private static partial void LogFailure(ILogger logger, string type, Exception exception);
}
