using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed class CancelBookingRequest
{
    [StringLength(500)]
    public string? Reason { get; init; }
}
