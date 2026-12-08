using SportsCenterManagement.Application.Contracts.Workout;

namespace SportsCenterManagement.Application.Interfaces;

public interface IWorkoutResultService
{
    Task<WorkoutResultPageResponse> ListAsync(
        WorkoutResultQuery query,
        Guid coachId,
        CancellationToken cancellationToken = default);

    Task<WorkoutResultPageResponse> ListForMemberAsync(
        WorkoutResultQuery query,
        string userId,
        CancellationToken cancellationToken = default);

    Task<WorkoutResultResult> RecordAsync(
        CreateWorkoutResultRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
