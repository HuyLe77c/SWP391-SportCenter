using SportsCenterManagement.Application.Contracts.Notifications;

namespace SportsCenterManagement.Application.Interfaces;

/// <summary>Chapter 16, section 16.1: a user only ever reads and marks their own notifications.</summary>
public interface INotificationService
{
    Task<NotificationPageResponse> ListAsync(
        NotificationQuery query,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<int> UnreadCountAsync(string? actorUserId, CancellationToken cancellationToken = default);

    Task<NotificationActionResult> MarkReadAsync(
        Guid notificationId,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<NotificationActionResult> MarkAllReadAsync(
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<NotificationActionResult> SendFromCoachAsync(
        SendCoachNotificationRequest request,
        Guid coachId,
        CancellationToken cancellationToken = default);
}
