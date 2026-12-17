using System.Globalization;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Payments.SePay;

public static class SePayPaymentInstructions
{
    public static PaymentInstructionsResponse Create(Payment payment)
    {
        var account = string.IsNullOrWhiteSpace(payment.BankSubAccount) ? payment.BankAccountNumber ?? "" : payment.BankSubAccount;
        var bankBin = SePayBanks.Bin(payment.BankCode ?? "");
        var bank = string.IsNullOrEmpty(bankBin) ? payment.BankCode ?? "" : bankBin;
        var reference = payment.TransferReference ?? "";
        var url = "https://vietqr.app/img?acc=" + Uri.EscapeDataString(account)
            + "&bank=" + Uri.EscapeDataString(bank) + "&amount=" + payment.Amount.ToString("0", CultureInfo.InvariantCulture)
            + "&des=" + Uri.EscapeDataString(reference) + "&template=compact";
        return new(bank, account, payment.AccountHolder ?? "", payment.Amount, payment.Currency, reference, url);
    }
}
