using SportsCenterManagement.Application.Contracts.Support;

namespace SportsCenterManagement.Application.Interfaces;

/// <summary>Chapter 16, section 16.2: member requests handled by reception or management.</summary>
public interface ISupportRequestService
{
    Task<SupportRequestResult<SupportRequestResponse>> CreateAsync(
        CreateSupportRequestRequest request,
        SupportActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<SupportRequestResult<SupportRequestPageResponse>> ListAsync(
        SupportRequestQuery query,
        SupportActor actor,
        CancellationToken cancellationToken = default);

    Task<SupportRequestResult<SupportRequestResponse>> GetAsync(
        Guid supportRequestId,
        SupportActor actor,
        CancellationToken cancellationToken = default);

    Task<SupportRequestResult<SupportRequestResponse>> AssignAsync(
        Guid supportRequestId,
        Guid employeeId,
        SupportActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<SupportRequestResult<SupportRequestResponse>> ReplyAsync(
        Guid supportRequestId,
        string? body,
        SupportActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<SupportRequestResult<SupportRequestResponse>> ChangeStatusAsync(
        Guid supportRequestId,
        string? status,
        SupportActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
