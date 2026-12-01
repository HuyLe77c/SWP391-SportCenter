using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Settings;

/// <summary>
/// Reads the numeric rules stored in the <c>bookingPolicy</c> setting row, keeping the
/// fallback behaviour in one place for class booking and PT scheduling.
/// </summary>
internal static class PolicySettings
{
    public const string BookingPolicyName = "bookingPolicy";

    public static async Task<int> IntAsync(
        SportsCenterDbContext db,
        string propertyName,
        int fallback,
        CancellationToken cancellationToken)
    {
        var json = await ReadAsync(db, cancellationToken);
        if (json is null)
        {
            return fallback;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty(propertyName, out var value)
                && value.TryGetInt32(out var result)
                && result >= 0
                ? result
                : fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }

    /// <summary>
    /// Reads a flag from the same policy row. `true`/`false`, `1`/`0` and their string
    /// spellings all work so an operator can edit the setting without a schema change.
    /// </summary>
    public static async Task<bool> BoolAsync(
        SportsCenterDbContext db,
        string propertyName,
        bool fallback,
        CancellationToken cancellationToken)
    {
        var json = await ReadAsync(db, cancellationToken);
        if (json is null)
        {
            return fallback;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty(propertyName, out var value))
            {
                return fallback;
            }

            return value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Number when value.TryGetInt32(out var number) => number != 0,
                JsonValueKind.String when bool.TryParse(value.GetString(), out var text) => text,
                _ => fallback,
            };
        }
        catch (JsonException)
        {
            return fallback;
        }
    }

    private static async Task<string?> ReadAsync(
        SportsCenterDbContext db,
        CancellationToken cancellationToken)
    {
        var json = await db.Settings
            .AsNoTracking()
            .Where(setting => setting.Name == BookingPolicyName)
            .Select(setting => setting.ValueJson)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(json) ? null : json;
    }
}
