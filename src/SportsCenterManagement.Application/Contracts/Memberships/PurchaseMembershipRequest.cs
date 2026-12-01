using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class PurchaseMembershipRequest
{
    public Guid PlanId { get; init; }

    public Guid? ReceivedByEmployeeId { get; init; }
}
