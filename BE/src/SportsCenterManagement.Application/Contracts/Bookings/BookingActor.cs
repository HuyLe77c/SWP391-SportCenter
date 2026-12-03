namespace SportsCenterManagement.Application.Contracts.Bookings;

/// <summary>
/// The signed-in caller. The member identity is always resolved from this account,
/// never accepted from the request body.
/// </summary>
public sealed record BookingActor(string? UserId, bool IsStaff);
