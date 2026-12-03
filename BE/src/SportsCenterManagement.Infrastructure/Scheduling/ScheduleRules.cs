using System.Security.Cryptography;

namespace SportsCenterManagement.Infrastructure.Scheduling;

/// <summary>
/// Status vocabulary, code generation and text helpers shared by the schedule services.
/// Keeping the statuses and the code format in one place stops the sport, class, session
/// and booking services from drifting apart on the same values.
/// </summary>
internal static class ScheduleRules
{
    public const string SportActivityType = "Sport";

    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Paused = "Paused";
    public const string Archived = "Archived";

    public const string Scheduled = "Scheduled";
    public const string Open = "Open";
    public const string Full = "Full";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public const string Confirmed = "Confirmed";
    public const string NoShow = "NoShow";

    private static readonly string[] KnownStatuses =
    [
        Draft,
        Published,
        Paused,
        Archived,
        Scheduled,
        Open,
        Full,
        InProgress,
        Completed,
        Cancelled,
        Confirmed,
        NoShow,
    ];

    public static bool HasStarted(DateTime startAt, DateTime now) => startAt <= now;

    public static bool IsFinished(string status) => status is Completed or InProgress;

    public static string? Trim(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string NormalizeStatus(string status)
    {
        var trimmed = status.Trim();
        if (trimmed.Length == 0)
        {
            return trimmed;
        }

        // Statuses such as InProgress and NoShow cannot be rebuilt by simple casing,
        // so the value is matched against the known vocabulary instead.
        var known = KnownStatuses.FirstOrDefault(item =>
            string.Equals(item, trimmed, StringComparison.OrdinalIgnoreCase));

        return known ?? char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
    }

    public static bool IsValidCode(string code)
        => code.Length is >= 2 and <= 30
            && code.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    public static string? NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var trimmed = code.Trim().ToUpperInvariant();
        return IsValidCode(trimmed) ? trimmed : null;
    }

    public static string CreateCode(string prefix, bool includeDate)
        => includeDate
            ? $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant()
            : $"{prefix}-{RandomNumberGenerator.GetHexString(6)}".ToUpperInvariant();
}
