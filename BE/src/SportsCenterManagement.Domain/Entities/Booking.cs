namespace SportsCenterManagement.Domain.Entities;

public sealed class Booking
{
    public Guid BookingId { get; set; }
    public string BookingNumber { get; set; } = string.Empty;
    public Guid SessionId { get; set; }
    public Guid MemberId { get; set; }
    public Guid MembershipId { get; set; }
    public string Status { get; set; } = "Confirmed";
    public DateTime BookedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelledBy { get; set; }
    public string? CancellationReason { get; set; }
    public byte[] Version { get; set; } = [];
}
