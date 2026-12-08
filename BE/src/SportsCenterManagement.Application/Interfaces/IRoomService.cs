using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Rooms;

namespace SportsCenterManagement.Application.Interfaces;

public interface IRoomService
{
    Task<RoomPageResponse> SearchAsync(RoomQuery query, CancellationToken cancellationToken = default);

    Task<RoomResult> GetAsync(Guid roomId, CancellationToken cancellationToken = default);

    Task<RoomResult> CreateAsync(
        CreateRoomRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<RoomResult> UpdateAsync(
        Guid roomId,
        UpdateRoomRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> SetActiveAsync(
        Guid roomId,
        bool isActive,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> DeleteAsync(
        Guid roomId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}

