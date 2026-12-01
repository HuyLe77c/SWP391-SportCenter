using Microsoft.EntityFrameworkCore;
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
        Guid relatedId,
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
        Guid relatedId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(recipientUserId))
        {
            return false;
        }

        var alreadySent = await db.Messages
            .AsNoTracking()
            .AnyAsync(
                row => row.MessageType == "Notification"
                    && row.RecipientUserId == recipientUserId
                    && row.Category == type
                    && row.RelatedType == relatedType
                    && row.RelatedId == relatedId,
                cancellationToken);

        if (alreadySent)
        {
            return false;
        }

        db.Messages.Add(new Message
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
        });

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not write the {Type} notification.")]
    private static partial void LogFailure(ILogger logger, string type, Exception exception);
}
