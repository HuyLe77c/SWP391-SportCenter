using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class StartMembershipRenewalRequest : IValidatableObject
{
    public Guid? PlanId { get; init; }

    public string PaymentMethod { get; init; } = "BankTransfer";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.Equals(PaymentMethod, "BankTransfer", StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "PaymentMethod must be BankTransfer for online renewal.",
                [nameof(PaymentMethod)]);
        }
    }
}

