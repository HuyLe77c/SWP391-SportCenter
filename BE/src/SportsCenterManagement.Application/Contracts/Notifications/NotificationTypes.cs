namespace SportsCenterManagement.Application.Contracts.Notifications;

/// <summary>
/// Chapter 16, section 16.1. The code stored in <c>Messages.Category</c> for a notification
/// row, so a reader can tell which business event produced it.
/// </summary>
public static class NotificationTypes
{
    public const string AccountCreated = "NOTI-001";
    public const string MembershipActivated = "NOTI-002";
    public const string MembershipExpiring = "NOTI-003";
    public const string MembershipExpired = "NOTI-004";
    public const string BookingConfirmed = "NOTI-005";
    public const string BookingCancelled = "NOTI-006";
    public const string SessionRescheduled = "NOTI-007";
    public const string SessionCancelled = "NOTI-008";
    public const string PtSessionConfirmed = "NOTI-009";
    public const string PtSessionCancelled = "NOTI-010";
    public const string PaymentSucceeded = "NOTI-011";
    public const string SupportRequestCreated = "NOTI-012";
    public const string WorkoutPlanShared = "NOTI-013";
    public const string CoachMessage = "NOTI-014";

    public const string SupportReplyReceived = "NOTI-015";

    public static readonly string[] All =
    [
        AccountCreated,
        MembershipActivated,
        MembershipExpiring,
        MembershipExpired,
        BookingConfirmed,
        BookingCancelled,
        SessionRescheduled,
        SessionCancelled,
        PtSessionConfirmed,
        PtSessionCancelled,
        PaymentSucceeded,
        SupportRequestCreated,
        WorkoutPlanShared,
        CoachMessage,
        SupportReplyReceived,
    ];
}
