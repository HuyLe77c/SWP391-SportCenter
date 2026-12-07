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

    /// <summary>Section 6.7 / MEMBER-005: one paged group of the member history.</summary>
    Task<MemberHistoryResult> GetHistoryAsync(
        Guid memberId,
        MemberHistoryQuery query,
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

    /// <summary>
    /// Creates (or links) the Identity account for an active member. A manager can supply
    /// an initial password for a new account; otherwise a password-setup link is emailed.
    /// </summary>
    Task<MemberResult> ProvisionAccountAsync(
        Guid memberId,
        MemberActor actor,
        string? ipAddress,
        ProvisionMemberAccountRequest? request = null,
        CancellationToken cancellationToken = default);

    Task<OperationResult> ActivateAsync(
        Guid memberId,
        MemberActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
