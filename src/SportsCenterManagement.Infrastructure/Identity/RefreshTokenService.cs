using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Identity;

public sealed record IssuedRefreshToken(string UserId, string Token, DateTimeOffset ExpiresAtUtc);

public sealed class RefreshTokenService(SportsCenterDbContext db, IOptions<JwtOptions> options)
{
    public const string LoginProvider = "SportsCenterManagement";

    private const string NamePrefix = "RefreshToken:";
    private readonly JwtOptions _options = options.Value;

    public async Task<IssuedRefreshToken> IssueAsync(string userId, CancellationToken cancellationToken = default)
    {
        var issued = Create(userId);
        db.UserTokens.Add(ToRow(userId, issued));
        await db.SaveChangesAsync(cancellationToken);
        return issued;
    }

    public async Task<IssuedRefreshToken?> RotateAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        var record = await FindAsync(rawToken, cancellationToken);
        if (record is null)
        {
            return null;
        }

        if (!TryReadExpiry(record, out var expiresAt) || expiresAt <= DateTimeOffset.UtcNow)
        {
            db.UserTokens.Remove(record);
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        var issued = Create(record.UserId);
        db.UserTokens.Remove(record);
        db.UserTokens.Add(ToRow(record.UserId, issued));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }

        return issued;
    }

    public async Task RevokeAsync(string rawToken, string userId, CancellationToken cancellationToken = default)
    {
        var record = await FindAsync(rawToken, cancellationToken);
        if (record is null || record.UserId != userId)
        {
            return;
        }

        db.UserTokens.Remove(record);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAllAsync(string userId, CancellationToken cancellationToken = default)
    {
        var tokens = await db.UserTokens
            .Where(token => token.UserId == userId && token.LoginProvider == LoginProvider)
            .ToListAsync(cancellationToken);
        if (tokens.Count == 0)
        {
            return;
        }

        db.UserTokens.RemoveRange(tokens);
        await db.SaveChangesAsync(cancellationToken);
    }

    private IssuedRefreshToken Create(string userId)
    {
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        return new IssuedRefreshToken(userId, token, DateTimeOffset.UtcNow.AddDays(_options.RefreshTokenDays));
    }

    private static IdentityUserToken<string> ToRow(string userId, IssuedRefreshToken issued) => new()
    {
        UserId = userId,
        LoginProvider = LoginProvider,
        Name = NamePrefix + Hash(issued.Token),
        Value = issued.ExpiresAtUtc.ToString("O", CultureInfo.InvariantCulture),
    };

    private Task<IdentityUserToken<string>?> FindAsync(string rawToken, CancellationToken cancellationToken)
    {
        var name = NamePrefix + Hash(rawToken);
        return db.UserTokens.FirstOrDefaultAsync(
            token => token.LoginProvider == LoginProvider && token.Name == name,
            cancellationToken);
    }

    private static bool TryReadExpiry(IdentityUserToken<string> record, out DateTimeOffset expiresAt)
        => DateTimeOffset.TryParse(
            record.Value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out expiresAt);

    private static string Hash(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
