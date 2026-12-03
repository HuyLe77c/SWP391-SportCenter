using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Sports;

namespace SportsCenterManagement.Application.Interfaces;

public interface ISportService
{
    Task<SportPageResponse> SearchAsync(SportQuery query, CancellationToken cancellationToken = default);

    Task<SportResult> GetAsync(Guid sportId, CancellationToken cancellationToken = default);

    Task<SportResult> CreateAsync(
        CreateSportRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<SportResult> UpdateAsync(
        Guid sportId,
        UpdateSportRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> SetActiveAsync(
        Guid sportId,
        bool isActive,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
