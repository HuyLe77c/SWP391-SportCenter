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
        var json = await db.Settings
            .AsNoTracking()
            .Where(setting => setting.Name == BookingPolicyName)
            .Select(setting => setting.ValueJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(json))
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
}
