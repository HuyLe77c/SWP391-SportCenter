using SportsCenterManagement.Application.Contracts.Ai;

namespace SportsCenterManagement.Application.Interfaces;

public interface IAiAssistantService
{
    Task<AiResult<AiAssistantResponse>> AskAsync(
        string userId,
        string question,
        CancellationToken cancellationToken = default);

    Task<AiResult<AiWorkoutRecommendationResponse>> RecommendWorkoutAsync(
        Guid coachId,
        AiWorkoutRecommendationRequest request,
        CancellationToken cancellationToken = default);
}
