using SportsCenterManagement.Application.Contracts.Workout;

namespace SportsCenterManagement.Application.Interfaces;

public interface IWorkoutResultService
{
    Task<WorkoutResultResult> RecordAsync(
        CreateWorkoutResultRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}