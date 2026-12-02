using System.Text.Json;
using System.Text.Json.Serialization;

namespace SportsCenterManagement.Api.Configurations;

/// <summary>
/// SQL Server <c>datetime2</c> carries no offset, so a value read back is <see cref="DateTimeKind.Unspecified"/>
/// even though the system stores UTC. Responses therefore always leave as UTC with a trailing
/// <c>Z</c>, and input without an offset is treated as UTC instead of server-local time.
/// </summary>
public sealed class UtcDateTimeJsonConverter : JsonConverter<DateTime>
{
    public override DateTime Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var value = reader.GetDateTime();
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };
    }

    public override void Write(
        Utf8JsonWriter writer,
        DateTime value,
        JsonSerializerOptions options)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };

        writer.WriteStringValue(utc);
    }
}
