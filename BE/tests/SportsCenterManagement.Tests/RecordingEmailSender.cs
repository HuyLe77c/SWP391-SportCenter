using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Tests;

public sealed class RecordingEmailSender : IEmailSender
{
    public List<SentEmail> Messages { get; } = [];

    public Task SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default)
    {
        Messages.Add(new SentEmail(recipient, subject, body));
        return Task.CompletedTask;
    }

    public static string ExtractToken(string body)
    {
        const string marker = "token=";
        var index = body.LastIndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            throw new InvalidOperationException("The message does not contain a reset token.");
        }

        return Uri.UnescapeDataString(body[(index + marker.Length)..].Trim());
    }

    public static string ExtractCode(string body)
    {
        // The code always appears before the reset link, whose token may contain digits.
        var linkIndex = body.IndexOf("token=", StringComparison.Ordinal);
        var scope = linkIndex > 0 ? body[..linkIndex] : body;
        var match = System.Text.RegularExpressions.Regex.Match(scope, @"(?<!\d)(\d{6})(?!\d)");
        if (!match.Success)
        {
            throw new InvalidOperationException("The message does not contain a six-digit code.");
        }

        return match.Groups[1].Value;
    }

    public sealed record SentEmail(string To, string Subject, string Body);
}
