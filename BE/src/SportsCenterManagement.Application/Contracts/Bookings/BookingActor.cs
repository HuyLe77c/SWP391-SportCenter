namespace SportsCenterManagement.Application.Contracts.Bookings;

/// <summary>
/// Self-service uses the caller's linked profile. Only staff may specify another member.
/// </summary>
public sealed record BookingActor(string? UserId, bool IsStaff);
