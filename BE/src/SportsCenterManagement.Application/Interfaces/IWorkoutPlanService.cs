using SportsCenterManagement.Application.Contracts.Workout;

namespace SportsCenterManagement.Application.Interfaces;

public interface IWorkoutPlanService
{
    Task<WorkoutPlanResult> CreateAsync(
        CreateWorkoutPlanRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<WorkoutPlanPageResponse> ListAsync(
        WorkoutPlanQuery query,
        Guid coachId,
        CancellationToken cancellationToken = default);

    Task<WorkoutPlanPageResponse> ListForMemberAsync(
        WorkoutPlanQuery query,
        string userId,
        CancellationToken cancellationToken = default);

    Task<WorkoutPlanResult> GetAsync(
        Guid workoutPlanId,
        Guid coachId,
        CancellationToken cancellationToken = default);

    Task<WorkoutPlanResult> GetForMemberAsync(
        Guid workoutPlanId,
        string userId,
        CancellationToken cancellationToken = default);

    Task<WorkoutPlanResult> UpdateAsync(
        Guid workoutPlanId,
        UpdateWorkoutPlanRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<WorkoutPlanResult> ArchiveAsync(
        Guid workoutPlanId,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<WorkoutPlanResult> EvaluateAsync(
        Guid workoutPlanId,
        EvaluateMemberRequest request,
        Guid coachId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
