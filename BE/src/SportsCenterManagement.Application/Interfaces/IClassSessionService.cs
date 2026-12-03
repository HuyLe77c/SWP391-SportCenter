using SportsCenterManagement.Application.Contracts.Sessions;

namespace SportsCenterManagement.Application.Interfaces;

public interface IClassSessionService
{
    Task<SessionPageResponse> SearchAsync(
        SessionQuery query,
        SessionScope scope,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<SessionResult> GetAsync(
        Guid sessionId,
        SessionScope scope,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<SessionResult> CreateAsync(
        CreateSessionRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<SessionResult> UpdateAsync(
        Guid sessionId,
        UpdateSessionRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<SessionResult> RescheduleAsync(
        Guid sessionId,
        RescheduleSessionRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<SessionResult> CancelAsync(
        Guid sessionId,
        CancelSessionRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<SessionResult> AssignCoachAsync(
        Guid sessionId,
        AssignCoachRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
