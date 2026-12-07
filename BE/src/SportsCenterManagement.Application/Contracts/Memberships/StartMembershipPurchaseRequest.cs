using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class StartMembershipPurchaseRequest : IValidatableObject
{
    public Guid PlanId { get; init; }
    public string PaymentMethod { get; init; } = "Cash";
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if(PlanId==Guid.Empty)yield return new ValidationResult("PlanId is required.",[nameof(PlanId)]);
        if(!string.Equals(PaymentMethod,"Cash",StringComparison.OrdinalIgnoreCase) && !string.Equals(PaymentMethod,"BankTransfer",StringComparison.OrdinalIgnoreCase))
            yield return new ValidationResult("PaymentMethod must be Cash or BankTransfer.",[nameof(PaymentMethod)]);
    }
}
