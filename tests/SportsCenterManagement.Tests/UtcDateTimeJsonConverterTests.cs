using System.Text.Json;
using SportsCenterManagement.Api.Configurations;

namespace SportsCenterManagement.Tests;

/// <summary>
/// SQL Server <c>datetime2</c> round-trips as an unspecified <see cref="DateTime"/>, so the API
/// must always emit UTC with a trailing <c>Z</c>; a client that receives a bare timestamp would
/// otherwise read it in its own local time.
/// </summary>
public sealed class UtcDateTimeJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new UtcDateTimeJsonConverter() },
    };

    [Fact]
    public void UtcAndUnspecifiedTimestampsAreWrittenWithZ()
    {
        var utc = new DateTime(2026, 12, 1, 17, 0, 0, DateTimeKind.Utc);
        var stored = new DateTime(2026, 12, 1, 17, 0, 0, DateTimeKind.Unspecified);

        var utcJson = JsonSerializer.Serialize(new { issuedAt = utc }, Options);
        var storedJson = JsonSerializer.Serialize(new { issuedAt = stored }, Options);

        Assert.Equal("{\"issuedAt\":\"2026-12-01T17:00:00Z\"}", utcJson);
        Assert.Equal(utcJson, storedJson);
        Assert.EndsWith("Z\"}", storedJson, StringComparison.Ordinal);
    }

    [Fact]
    public void LocalTimestampsAreConvertedToUtc()
    {
        var local = new DateTime(2026, 12, 2, 0, 30, 0, DateTimeKind.Local);

        var json = JsonSerializer.Serialize(new { at = local }, Options);

        Assert.Equal(
            $"{{\"at\":\"{local.ToUniversalTime():yyyy-MM-dd'T'HH:mm:ss}Z\"}}",
            json);
    }

    [Fact]
    public void TimestampWithZReadsBackAsUtc()
    {
        const string json = "{\"at\":\"2026-12-01T17:00:00Z\"}";

        var value = JsonSerializer.Deserialize<TimestampHolder>(json, Options);

        Assert.NotNull(value);
        Assert.Equal(DateTimeKind.Utc, value.At.Kind);
        Assert.Equal(new DateTime(2026, 12, 1, 17, 0, 0, DateTimeKind.Utc), value.At);
    }

    private sealed class TimestampHolder
    {
        public DateTime At { get; init; }
    }
}
