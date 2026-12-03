using SportsCenterManagement.Application.Contracts.CheckIns;

namespace SportsCenterManagement.Application.Interfaces;

public interface ICheckInService
{
    /// <summary>Booked sessions of one local day with their check-in state.</summary>
    Task<CheckInDayResponse> GetDayAsync(
        DateOnly? localDate,
        CancellationToken cancellationToken = default);

    /// <summary>Records the arrival of a member for a confirmed booking.</summary>
    Task<CheckInResult> CheckInAsync(
        CheckInRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
