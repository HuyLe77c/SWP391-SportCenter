using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Exercises;

namespace SportsCenterManagement.Application.Interfaces;

public interface IExerciseService
{
    Task<ExercisePageResponse> SearchAsync(ExerciseQuery query, CancellationToken cancellationToken = default);
    Task<ExerciseResult> GetAsync(Guid exerciseId, CancellationToken cancellationToken = default);
    Task<ExerciseResult> CreateAsync(CreateExerciseRequest request, string? actorUserId, string? ipAddress, CancellationToken cancellationToken = default);
    Task<ExerciseResult> UpdateAsync(Guid exerciseId, UpdateExerciseRequest request, string? actorUserId, string? ipAddress, CancellationToken cancellationToken = default);
    Task<OperationResult> SetActiveAsync(Guid exerciseId, bool isActive, string? actorUserId, string? ipAddress, CancellationToken cancellationToken = default);
}
