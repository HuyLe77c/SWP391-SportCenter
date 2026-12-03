using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed class CreateBookingRequest
{
    [Required]
    public Guid SessionId { get; init; }

    /// <summary>
    /// Optional: when omitted the member's current active membership is used.
    /// </summary>
    public Guid? MembershipId { get; init; }

    /// <summary>
    /// Staff only. A receptionist or manager books for this member; the member account itself is
    /// always resolved from the signed-in token, so a member cannot book for somebody else.
    /// </summary>
    public Guid? MemberId { get; init; }
}
