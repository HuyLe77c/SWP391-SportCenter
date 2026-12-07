using SportsCenterManagement.Application.Contracts.Memberships;

namespace SportsCenterManagement.Application.Interfaces;

public interface ICashMembershipOperations
{
    Task<MembershipResult> PurchaseAsync(Guid memberId, PurchaseMembershipRequest request, string? actorUserId,
        string? ipAddress, string? idempotencyKey, CancellationToken cancellationToken = default);
    Task<MembershipResult> RenewAsync(Guid membershipId, RenewMembershipRequest request, string? actorUserId,
        string? ipAddress, string? idempotencyKey, CancellationToken cancellationToken = default);
}
