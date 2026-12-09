using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Infrastructure.Notifications;

/// <summary>
/// HTTPS delivery through the Mailjet API on port 443. Use this when the host blocks outbound
/// SMTP and a Brevo account is not available. Configure "Email:MailjetApiKey" and
/// "Email:MailjetSecretKey" plus a verified "Email:FromEmail" sender address.
/// </summary>
public sealed partial class MailjetEmailSender(
    HttpClient httpClient,
    EmailOptions options,
    ILogger<MailjetEmailSender> logger) : IEmailSender
{
    private static readonly Uri Endpoint = new("https://api.mailjet.com/v3.1/send");

    public async Task SendAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{options.MailjetApiKey}:{options.MailjetSecretKey}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Headers.TryAddWithoutValidation("accept", "application/json");
        request.Content = JsonContent.Create(new
        {
            Messages = new[]
            {
                new
                {
                    From = new { Email = options.FromEmail, Name = options.FromName },
                    To = new[] { new { Email = recipient } },
                    Subject = subject,
                    TextPart = body,
                },
            },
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent an email to {Recipient} through the Mailjet HTTPS API.")]
    private static partial void LogEmailSent(ILogger logger, string recipient);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Mailjet rejected the message for {Recipient} with status {StatusCode}: {Detail}")]
    private static partial void LogEmailRejected(ILogger logger, string recipient, int statusCode, string detail);
}
