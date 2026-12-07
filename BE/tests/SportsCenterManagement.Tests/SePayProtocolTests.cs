using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Payments.SePay;

namespace SportsCenterManagement.Tests;

public sealed class SePayProtocolTests
{
    [Theory]
    [InlineData("STB", "", false)]
    [InlineData("VCB", " ", true)]
    [InlineData("VCB", "bad/account", false)]
    public void EnabledOptionsRejectUnsupportedBankOrInvalidSubaccount(string bank, string subaccount, bool expected)
    {
        var options = new SePayOptions { Enabled = true, BankCode = bank, BankAccountNumber = "0000000000", AccountHolder = "SYNTHETIC", WebhookSecret = new string('x', 32), BankSubAccount = subaccount };
        Assert.Equal(expected, new SePayOptionsValidator().Validate(null, options).Succeeded);
    }

    [Fact]
    public void BlankSubaccountUsesMainAccountInQr()
    {
        var payment = new Payment { BankCode = "VCB", BankAccountNumber = "0000000000", BankSubAccount = " ", Amount = 100000, TransferReference = "SPORTABC" };
        Assert.Equal("0000000000", SePayPaymentInstructions.Create(payment).AccountNumber);
    }
    [Fact]
    public void DisabledOptionsAreValidButEnabledNeedsBankAndSecret()
    {
        var validator = new SePayOptionsValidator();
        Assert.True(validator.Validate(null, new SePayOptions()).Succeeded);
        Assert.True(validator.Validate(null, new SePayOptions { Enabled = true }).Failed);
    }

    [Fact]
    public void SignatureUsesOriginalBodyAndRejectsExpiredOrAlteredMessages()
    {
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var validator = new SePaySignatureValidator(Options.Create(new SePayOptions { Enabled = true, WebhookSecret = secret }));
        var now = DateTimeOffset.UtcNow;
        var timestamp = now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var body = Encoding.UTF8.GetBytes("{ \"content\": \"Thanh toán\" }");
        var signed = Encoding.UTF8.GetBytes(timestamp + ".").Concat(body).ToArray();
        var signature = "sha256=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed)).ToLowerInvariant();
        Assert.True(validator.IsValid(body, signature, timestamp, now));
        Assert.False(validator.IsValid(Encoding.UTF8.GetBytes("{}"), signature, timestamp, now));
        Assert.False(validator.IsValid(body, signature, timestamp, now.AddSeconds(301)));
        Assert.False(validator.IsValid(body, null, timestamp, now));
        Assert.False(validator.IsValid(body, signature, "invalid", now));
    }

    [Fact]
    public void InstructionsUseOnlyStoredAccountAmountAndReference()
    {
        var payment = new Payment { BankCode = "VCB", BankAccountNumber = "0000000000", AccountHolder = "SYNTHETIC CENTRE", Amount = 125000, Currency = "VND", TransferReference = "SPORTABC123" };
        var result = SePayPaymentInstructions.Create(payment);
        Assert.Equal(payment.Amount, result.Amount);
        Assert.Equal(payment.TransferReference, result.TransferContent);
        Assert.StartsWith("https://vietqr.app/img?", result.QrUrl);
        Assert.Contains("amount=125000", result.QrUrl, StringComparison.Ordinal);
        Assert.Contains("des=SPORTABC123", result.QrUrl, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", result.QrUrl, StringComparison.OrdinalIgnoreCase);
    }
}
