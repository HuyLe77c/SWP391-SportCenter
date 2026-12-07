namespace SportsCenterManagement.Infrastructure.Payments.SePay;

public sealed class SePayOptions
{
    public bool Enabled { get; set; }
    public string BankCode { get; set; } = "";
    public string BankAccountNumber { get; set; } = "";
    public string AccountHolder { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    public string TransferPrefix { get; set; } = "SPORT";
    public int PaymentLifetimeMinutes { get; set; } = 15;
    public int AllowedTimestampSkewSeconds { get; set; } = 300;
    public bool TestMode { get; set; }
    public string? BankSubAccount { get; set; }
}
