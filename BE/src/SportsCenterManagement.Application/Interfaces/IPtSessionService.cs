using SportsCenterManagement.Application.Contracts.PT;

namespace SportsCenterManagement.Application.Interfaces;

public interface IPtSessionService
{
    Task<PtSessionResult> CreateAsync(
        CreatePTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<PtSessionListResult> ListMineAsync(
        PtSessionQuery query,
        PtSessionActor actor,
        CancellationToken cancellationToken = default);

    Task<PtSessionResult> GetAsync(
        Guid ptSessionId,
        PtSessionActor actor,
        CancellationToken cancellationToken = default);

    Task<PtAvailabilityResult> GetAvailabilityAsync(
        Guid coachId,
        DateOnly onDate,
        int? durationMinutes,
        CancellationToken cancellationToken = default);

    Task<PtSessionResult> CancelAsync(
        Guid ptSessionId,
        CancelPTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<PtSessionResult> CompleteAsync(
        Guid ptSessionId,
        CompletePTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<PtSessionResult> MarkNoShowAsync(
        Guid ptSessionId,
        NoShowPTSessionRequest request,
        PtSessionActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
