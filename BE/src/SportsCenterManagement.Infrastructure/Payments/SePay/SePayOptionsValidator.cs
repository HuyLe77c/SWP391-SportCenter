using Microsoft.Extensions.Options;

namespace SportsCenterManagement.Infrastructure.Payments.SePay;

public sealed class SePayOptionsValidator : IValidateOptions<SePayOptions>
{
    public ValidateOptionsResult Validate(string? name, SePayOptions options)
    {
        if (!options.Enabled) return ValidateOptionsResult.Success;
        if (!SePayBanks.IsSupported(options.BankCode) || string.IsNullOrWhiteSpace(options.BankCode) || options.BankCode.Length > 50
            || string.IsNullOrWhiteSpace(options.BankAccountNumber) || options.BankAccountNumber.Length > 50
            || !options.BankAccountNumber.All(char.IsAsciiLetterOrDigit)
            || string.IsNullOrWhiteSpace(options.AccountHolder) || options.AccountHolder.Length > 150
            || string.IsNullOrWhiteSpace(options.WebhookSecret) || options.WebhookSecret.Length < 32
            || options.TransferPrefix.Length is < 2 or > 12 || !options.TransferPrefix.All(char.IsAsciiLetterUpper)
            || options.PaymentLifetimeMinutes != 15 || options.AllowedTimestampSkewSeconds is < 1 or > 300
            || options.BankSubAccount?.Length > 50
            || !string.IsNullOrWhiteSpace(options.BankSubAccount) && !options.BankSubAccount.All(char.IsAsciiLetterOrDigit))
            return ValidateOptionsResult.Fail("Enabled SePay requires a valid bank/account/holder, a secret of at least 32 characters, uppercase prefix, 15-minute lifetime and timestamp skew at most 300 seconds.");
        return ValidateOptionsResult.Success;
    }
}
