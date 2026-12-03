using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Infrastructure.Notifications;

/// <summary>
/// Fallback used while no Smtp:Host is configured: the mail is written to
/// %TEMP%\sportscenter-emails and printed to the application log so the emailed
/// confirmation/reset code can still be read during local development.
/// </summary>
public sealed partial class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        var directory = Path.Combine(Path.GetTempPath(), "sportscenter-emails");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.txt");
        var content = $"To: {recipient}{Environment.NewLine}Subject: {subject}{Environment.NewLine}{Environment.NewLine}{body}";
        await File.WriteAllTextAsync(file, content, cancellationToken);
        LogEmailQueued(logger, recipient, subject, file, Environment.NewLine + body);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "No SMTP host configured. Email for {Recipient} ({Subject}) was written to {File}. Content:{Body}")]
    private static partial void LogEmailQueued(
        ILogger logger,
        string recipient,
        string subject,
        string file,
        string body);
}
