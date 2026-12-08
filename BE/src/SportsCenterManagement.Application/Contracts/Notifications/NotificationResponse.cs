namespace SportsCenterManagement.Application.Contracts.Notifications;

public sealed class NotificationResponse
{
    public Guid NotificationId { get; init; }

    /// <summary>One of <see cref="NotificationTypes"/>.</summary>
    public string Type { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? RelatedEntityType { get; init; }
    public Guid? RelatedEntityId { get; init; }
    public bool IsRead { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ReadAt { get; init; }
}

public sealed class NotificationQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    /// <summary>When true only notifications that have not been read are returned.</summary>
    public bool UnreadOnly { get; init; }

    /// <summary>Optional code such as <c>NOTI-005</c>; an unknown code is rejected.</summary>
    public string? Type { get; init; }
}

public sealed class NotificationPageResponse
{
    public IReadOnlyList<NotificationResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
    public int UnreadCount { get; init; }
}

public sealed class SendCoachNotificationRequest
{
    public Guid MemberId { get; init; }
    public Guid? WorkoutPlanId { get; init; }
    public string? Title { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class NotificationActionResult
{
    private NotificationActionResult(string? errorCode, string? detail, int unreadCount)
    {
        ErrorCode = errorCode;
        Detail = detail;
        UnreadCount = unreadCount;
    }

    public bool Succeeded => ErrorCode is null;
    public string? ErrorCode { get; }
    public string? Detail { get; }
    public int UnreadCount { get; }

    public static NotificationActionResult Success(int unreadCount) => new(null, null, unreadCount);

    public static NotificationActionResult Failure(string errorCode, string detail) => new(errorCode, detail, 0);
}
