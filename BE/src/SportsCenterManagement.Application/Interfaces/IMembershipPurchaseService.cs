using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Payments;

namespace SportsCenterManagement.Application.Interfaces;

public interface IMembershipPurchaseService
{
    Task<PaymentResult> StartAsync(StartMembershipPurchaseRequest request,string? userId,string? key,string? ipAddress,CancellationToken cancellationToken=default);

    Task<PaymentResult> StartRenewalAsync(
        Guid membershipId,
        StartMembershipRenewalRequest request,
        string? userId,
        bool isStaff,
        string? key,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
