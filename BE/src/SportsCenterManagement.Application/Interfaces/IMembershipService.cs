using SportsCenterManagement.Application.Contracts.Memberships;

namespace SportsCenterManagement.Application.Interfaces;

public interface IMembershipService
{
    Task<MembershipResult> PurchaseAsync(
        Guid memberId,
        PurchaseMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<MembershipResult> GetAsync(
        Guid membershipId,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default);

    Task<MembershipListResponse> ListForMemberAsync(
        Guid memberId,
        int page,
        int pageSize,
        string? actorUserId,
        bool isStaff,
        CancellationToken cancellationToken = default);

    /// <summary>Section 20.5.4: the staff-wide membership list, filtered and paged.</summary>
    Task<MembershipListResponse> ListAsync(
        MembershipQuery query,
        CancellationToken cancellationToken = default);

    /// <summary>Section 20.5.4: the signed-in member's own memberships.</summary>
    Task<MembershipListResult> ListMineAsync(
        MembershipQuery query,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<MembershipResult> RenewAsync(
        Guid membershipId,
        RenewMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<MembershipResult> PauseAsync(
        Guid membershipId,
        PauseMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<MembershipResult> ResumeAsync(
        Guid membershipId,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<MembershipResult> CancelAsync(
        Guid membershipId,
        CancelMembershipRequest request,
        string? actorUserId,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<int> ExpireDueAsync(DateTime now, CancellationToken cancellationToken = default);

    Task<bool> OwnsMemberAsync(
        Guid memberId,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<EntitlementResponse> CheckEntitlementAsync(
        Guid memberId,
        string? benefitType,
        CancellationToken cancellationToken = default);
}
