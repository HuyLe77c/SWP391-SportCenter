using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Infrastructure.Notifications;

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
        LogEmailQueued(logger, recipient, file);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Queued an email for {Recipient} in {File}.")]
    private static partial void LogEmailQueued(ILogger logger, string recipient, string file);
}
