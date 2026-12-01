using SportsCenterManagement.Application.Contracts.Common;

namespace SportsCenterManagement.Application.Interfaces;

public interface IAccountService
{
    Task<OperationResult> LockAsync(
        string userId,
        string? reason,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> UnlockAsync(
        string userId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> ReplaceRolesAsync(
        string userId,
        IReadOnlyCollection<string> roles,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> RevokeSessionsAsync(
        string userId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
