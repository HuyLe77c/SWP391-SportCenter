using SportsCenterManagement.Application.Contracts.Classes;

namespace SportsCenterManagement.Application.Interfaces;

public interface IClassService
{
    Task<ClassPageResponse> SearchAsync(ClassQuery query, CancellationToken cancellationToken = default);

    Task<ClassResult> GetAsync(Guid classId, CancellationToken cancellationToken = default);

    Task<ClassResult> CreateAsync(
        CreateClassRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ClassResult> UpdateAsync(
        Guid classId,
        UpdateClassRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ClassResult> PublishAsync(
        Guid classId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ClassResult> PauseAsync(
        Guid classId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<ClassResult> ArchiveAsync(
        Guid classId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
