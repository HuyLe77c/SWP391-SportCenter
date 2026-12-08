namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed class BookingResponse
{
    public Guid BookingId { get; init; }
    public string BookingNumber { get; init; } = string.Empty;
    public Guid SessionId { get; init; }
    public Guid ClassId { get; init; }
    public string ClassNumber { get; init; } = string.Empty;
    public string ClassName { get; init; } = string.Empty;
    public string SportName { get; init; } = string.Empty;
    public Guid MemberId { get; init; }
    public string MemberName { get; init; } = string.Empty;
    public Guid MembershipId { get; init; }
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public string? Location { get; init; }
    public string SessionStatus { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTime BookedAt { get; init; }
    public DateTime? CancelledAt { get; init; }
    public string? CancelledBy { get; init; }
    public string? CancellationReason { get; init; }
}
