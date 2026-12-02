using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Infrastructure.Notifications;

/// <summary>
/// Gmail/SMTP delivery for real mail. Configured from the "Smtp" section (use a Gmail App
/// Password, never the account password). When no host is configured the app keeps writing
/// mails to %TEMP%\sportscenter-emails through <see cref="LoggingEmailSender"/>.
/// </summary>
public sealed partial class SmtpEmailSender(SmtpOptions options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private const int TimeoutMilliseconds = 20_000;

    public async Task SendAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        using var message = new MailMessage
        {
            From = new MailAddress(
                string.IsNullOrWhiteSpace(options.FromEmail) ? options.UserName : options.FromEmail,
                options.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false,
        };
        message.To.Add(recipient);

        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = options.UseStartTls,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(options.UserName, options.Password),
            Timeout = TimeoutMilliseconds,
        };

        await client.SendMailAsync(message, cancellationToken);
        LogEmailSent(logger, recipient, options.Host);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent an email to {Recipient} through {Host}.")]
    private static partial void LogEmailSent(ILogger logger, string recipient, string host);
}

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string Host { get; init; } = string.Empty;

    public int Port { get; init; } = 587;

    public string UserName { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string FromEmail { get; init; } = string.Empty;

    public string FromName { get; init; } = "SportHub";

    public bool UseStartTls { get; init; } = true;
}
