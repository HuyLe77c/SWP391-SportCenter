namespace SportsCenterManagement.Application.Contracts.Support;

public static class SupportStatuses
{
    public const string Open = "Open";
    public const string InProgress = "InProgress";
    public const string Resolved = "Resolved";
    public const string Closed = "Closed";

    public static readonly string[] All = [Open, InProgress, Resolved, Closed];
}

public static class SupportCategories
{
    public const string Account = "Account";
    public const string Membership = "Membership";
    public const string Booking = "Booking";
    public const string Payment = "Payment";
    public const string Training = "Training";
    public const string Technical = "Technical";
    public const string Other = "Other";

    public static readonly string[] All =
        [Account, Membership, Booking, Payment, Training, Technical, Other];
}
