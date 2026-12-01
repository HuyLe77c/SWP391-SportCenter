using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Members;

namespace SportsCenterManagement.Application.Interfaces;

public interface IMemberService
{
    Task<MemberPageResponse> SearchAsync(MemberQuery query, CancellationToken cancellationToken = default);

    Task<MemberResult> GetAsync(
        Guid memberId,
        MemberActor actor,
        CancellationToken cancellationToken = default);

    Task<MemberResult> CreateAsync(
        CreateMemberRequest request,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<MemberResult> UpdateAsync(
        Guid memberId,
        UpdateMemberRequest request,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> BlockAsync(
        Guid memberId,
        string reason,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<OperationResult> ActivateAsync(
        Guid memberId,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
