using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Infrastructure.Notifications;

/// <summary>
/// HTTPS delivery for hosts that block outbound SMTP traffic. Render free web services block
/// ports 25, 465 and 587, so the SMTP sender cannot deliver confirmation or reset codes there.
/// Configure "Email:ApiKey" with a Brevo API key and "Email:FromEmail" with a verified sender.
/// </summary>
public sealed partial class BrevoEmailSender(
    HttpClient httpClient,
    EmailOptions options,
    ILogger<BrevoEmailSender> logger) : IEmailSender
{
    private static readonly Uri Endpoint = new("https://api.brevo.com/v3/smtp/email");

    public async Task SendAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.TryAddWithoutValidation("api-key", options.ApiKey);
        request.Headers.TryAddWithoutValidation("accept", "application/json");
        request.Content = JsonContent.Create(new
        {
            sender = new { name = options.FromName, email = options.FromEmail },
            to = new[] { new { email = recipient } },
            subject,
            textContent = body,
        });

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            LogEmailRejected(logger, recipient, (int)response.StatusCode, detail);
            throw new HttpRequestException(
                $"The email provider rejected the message for {recipient} ({(int)response.StatusCode}).");
        }

        LogEmailSent(logger, recipient);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent an email to {Recipient} through the HTTPS email provider.")]
    private static partial void LogEmailSent(ILogger logger, string recipient);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "The email provider rejected the message for {Recipient} with status {StatusCode}: {Detail}")]
    private static partial void LogEmailRejected(ILogger logger, string recipient, int statusCode, string detail);
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Brevo (Sendinblue) API key. When set, email is sent over HTTPS instead of SMTP.</summary>
    public string ApiKey { get; init; } = string.Empty;

    /// <summary>Mailjet API key. Used only when "ApiKey" is empty.</summary>
    public string MailjetApiKey { get; init; } = string.Empty;

    /// <summary>Mailjet secret key, paired with "MailjetApiKey".</summary>
    public string MailjetSecretKey { get; init; } = string.Empty;

    /// <summary>A sender address verified in the Brevo or Mailjet account.</summary>
    public string FromEmail { get; init; } = string.Empty;

    public string FromName { get; init; } = "SportHub";
}
