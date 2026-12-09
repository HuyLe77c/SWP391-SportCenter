namespace SportsCenterManagement.Infrastructure.Notifications;

/// <summary>
/// Settings for the HTTPS email provider. Render free web services block outbound SMTP ports,
/// so the app sends codes through the Mailjet API on port 443.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Mailjet API key. Email goes over HTTPS when this and the secret key are set.</summary>
    public string MailjetApiKey { get; init; } = string.Empty;

    /// <summary>Mailjet secret key, paired with "MailjetApiKey".</summary>
    public string MailjetSecretKey { get; init; } = string.Empty;

    /// <summary>A sender address verified in the Mailjet account.</summary>
    public string FromEmail { get; init; } = string.Empty;

    public string FromName { get; init; } = "SportHub";
}
