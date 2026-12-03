using SportsCenterManagement.Application.Contracts.Memberships;

namespace SportsCenterManagement.Application.Interfaces;

public interface IPlanService
{
    Task<PlanPageResponse> SearchAsync(PlanQuery query, CancellationToken cancellationToken = default);

    Task<PlanResult> GetAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<PlanResult> CreateAsync(
        CreatePlanRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<PlanResult> UpdateAsync(
        Guid planId,
        UpdatePlanRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
