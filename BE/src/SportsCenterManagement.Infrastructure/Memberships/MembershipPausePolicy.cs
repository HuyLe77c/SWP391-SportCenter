using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Memberships;

internal sealed record MembershipPausePolicy(int MaxPauseDays, int MaxPausesPerMembership)
{
    // Operational defaults, not numeric limits prescribed by the DOCX.
    private static readonly MembershipPausePolicy Default = new(30, 2);

    public static async Task<MembershipPausePolicy> ReadAsync(SportsCenterDbContext db, CancellationToken cancellationToken)
    {
        var json = await db.Settings.AsNoTracking().Where(s => s.Name == "membershipPolicy")
            .Select(s => s.ValueJson).FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(json)) return Default;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return Default;
            var days = ReadNonnegative(doc.RootElement, "maxPauseDays", Default.MaxPauseDays);
            var count = ReadNonnegative(doc.RootElement, "maxPausesPerMembership", Default.MaxPausesPerMembership);
            // The approved SQL constraint permits at most 30 days per pause.
            return new MembershipPausePolicy(Math.Min(days, 30), count);
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    private static int ReadNonnegative(JsonElement root, string name, int fallback)
        => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
           && value.TryGetInt32(out var number) && number >= 0 ? number : fallback;
}
