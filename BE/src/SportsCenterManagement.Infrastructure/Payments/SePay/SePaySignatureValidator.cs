using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace SportsCenterManagement.Infrastructure.Payments.SePay;

public sealed class SePaySignatureValidator(IOptions<SePayOptions> options)
{
    public bool IsValid(ReadOnlyMemory<byte> body, string? signature, string? timestamp, DateTimeOffset now)
    {
        var config = options.Value;
        if (!config.Enabled || string.IsNullOrEmpty(config.WebhookSecret)
            || !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || Math.Abs((decimal)now.ToUnixTimeSeconds() - seconds) > config.AllowedTimestampSkewSeconds
            || signature is null || !signature.StartsWith("sha256=", StringComparison.Ordinal) || signature.Length != 71)
            return false;
        byte[] provided;
        try { provided = Convert.FromHexString(signature[7..]); }
        catch (FormatException) { return false; }
        var prefix = Encoding.UTF8.GetBytes(timestamp + ".");
        var data = new byte[prefix.Length + body.Length];
        prefix.CopyTo(data, 0);
        body.Span.CopyTo(data.AsSpan(prefix.Length));
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(config.WebhookSecret), data);
        return CryptographicOperations.FixedTimeEquals(expected, provided);
    }
}
