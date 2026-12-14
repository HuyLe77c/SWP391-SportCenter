using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class RenewMembershipRequest
{
    // Explicit consent to end the current term immediately at this full price.
    public decimal? UpgradePrice { get; init; }

    [Required]
    [Range(typeof(decimal), "0", "9999999999999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal? ReceivedAmount { get; init; }

    public Guid PlanId { get; init; }

    /// <summary>Optional confirmation of the signed-in employee ID. Another employee is forbidden.</summary>
    public Guid? ReceivedByEmployeeId { get; init; }
}
