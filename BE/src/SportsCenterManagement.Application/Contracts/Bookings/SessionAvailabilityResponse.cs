namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed class SessionAvailabilityResponse
{
    public Guid SessionId { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public int Capacity { get; init; }
    public int ConfirmedCount { get; init; }
    public int RemainingSeats { get; init; }
    /// <summary>
    /// True when the session is Open, has not started, its class is Published, and capacity remains.
    /// This snapshot excludes member-specific eligibility; booking creation rechecks every condition.
    /// </summary>
    public bool IsBookable { get; init; }
}
