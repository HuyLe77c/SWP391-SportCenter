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
}
