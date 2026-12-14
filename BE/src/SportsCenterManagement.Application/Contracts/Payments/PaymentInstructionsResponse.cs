namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed record PaymentInstructionsResponse(string BankCode, string AccountNumber, string AccountHolder,
    decimal Amount, string Currency, string TransferContent, string QrUrl);

public sealed record MembershipFulfillmentSnapshot(Guid PlanId, string Name, int DurationValue,
    string DurationUnit, string BenefitsJson, decimal Amount, Guid? RenewedFromMembershipId = null, bool IsUpgrade = false);
