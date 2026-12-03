using SportsCenterManagement.Application.Contracts.Coaches;

namespace SportsCenterManagement.Application.Interfaces;

public interface ICoachDirectoryService
{
    Task<CoachPageResponse> ListAsync(
        string? search,
        int page,
        int pageSize,
        bool isStaff,
        CancellationToken cancellationToken = default);

    Task<CoachAvailabilityResult> GetAvailabilityAsync(
        Guid coachId,
        DateTime? from,
        DateTime? toUtc,
        CancellationToken cancellationToken = default);

    Task<CoachStudentPageResponse> GetStudentsAsync(
        Guid coachId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CoachScheduleResult> GetScheduleAsync(
        Guid coachId,
        DateTime? from,
        DateTime? toUtc,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default);
}
