namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class RenewMembershipRequest
{
    public Guid PlanId { get; init; }

    public Guid? ReceivedByEmployeeId { get; init; }
}
