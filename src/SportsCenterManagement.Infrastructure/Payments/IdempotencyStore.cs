using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Payments;

public enum IdempotencyOutcome
{
    Disabled,
    New,
    Replay,
    Conflict,
    InProgress,
}

public sealed record IdempotencyClaim(
    IdempotencyOutcome Outcome,
    RequestKeyRecord? Record = null,
    string? ResultJson = null,
    int? ResultCode = null);

/// <summary>
/// Section 20.8: stores the Idempotency-Key, the user, the endpoint, the request hash and
/// the stored result, so a retried financial request returns the first answer instead of
/// creating a second order or payment.
/// </summary>
public sealed class IdempotencyStore(SportsCenterDbContext db)
{
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);

    public static string Hash(string payload)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();

    public async Task<IdempotencyClaim> ClaimAsync(
        string? userId,
        string apiPath,
        string? key,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return new IdempotencyClaim(IdempotencyOutcome.Disabled);
        }

        if (userId is null)
        {
            return new IdempotencyClaim(IdempotencyOutcome.Conflict);
        }

        var normalizedKey = key.Trim();
        if (normalizedKey.Length > 100)
        {
            return new IdempotencyClaim(IdempotencyOutcome.Conflict);
        }

        var existing = await db.RequestKeys
            .FirstOrDefaultAsync(
                record => record.UserId == userId
                    && record.ApiPath == apiPath
                    && record.RequestKey == normalizedKey,
                cancellationToken);
        if (existing is not null)
        {
            if (existing.Status == "Completed" && existing.ExpiresAt <= DateTime.UtcNow)
            {
                var reclaimedAt = DateTime.UtcNow;
                existing.Status = "Processing";
                existing.RequestHash = requestHash;
                existing.ResultCode = null;
                existing.ResultJson = null;
                existing.CreatedAt = reclaimedAt;
                existing.ExpiresAt = reclaimedAt.Add(Retention);
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    return new IdempotencyClaim(IdempotencyOutcome.New, existing);
                }
                catch (DbUpdateConcurrencyException)
                {
                    db.Entry(existing).State = EntityState.Detached;
                    var winner = await db.RequestKeys.AsNoTracking().SingleAsync(
                        row => row.RequestId == existing.RequestId, cancellationToken);
                    return Classify(winner, requestHash);
                }
            }
            return Classify(existing, requestHash);
        }

        var now = DateTime.UtcNow;
        var record = new RequestKeyRecord
        {
            RequestId = Guid.NewGuid(),
            UserId = userId,
            ApiPath = apiPath,
            RequestKey = normalizedKey,
            RequestHash = requestHash,
            Status = "Processing",
            CreatedAt = now,
            ExpiresAt = now.Add(Retention),
        };

        db.RequestKeys.Add(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent request inserted the same key first; answer from its row.
            db.Entry(record).State = EntityState.Detached;
            var raced = await db.RequestKeys
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    row => row.UserId == userId
                        && row.ApiPath == apiPath
                        && row.RequestKey == normalizedKey,
                    cancellationToken);
            return raced is null
                ? new IdempotencyClaim(IdempotencyOutcome.Conflict)
                : Classify(raced, requestHash);
        }

        return new IdempotencyClaim(IdempotencyOutcome.New, record);
    }

    public async Task CompleteAsync(
        IdempotencyClaim claim,
        int resultCode,
        string resultJson,
        CancellationToken cancellationToken = default)
    {
        if (claim.Record is null)
        {
            return;
        }

        claim.Record.Status = "Completed";
        claim.Record.ResultCode = resultCode;
        claim.Record.ResultJson = resultJson;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Drops the claim when the request failed, so the client may retry the same key with
    /// corrected input. Failures never leave a side effect behind.
    /// </summary>
    public async Task ReleaseAsync(IdempotencyClaim claim, CancellationToken cancellationToken = default)
    {
        if (claim.Record is null)
        {
            return;
        }

        db.RequestKeys.Remove(claim.Record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The row was already removed by another request; nothing left to release.
        }
    }

    private static IdempotencyClaim Classify(RequestKeyRecord record, string requestHash)
    {
        if (!string.Equals(record.RequestHash, requestHash, StringComparison.OrdinalIgnoreCase))
        {
            return new IdempotencyClaim(IdempotencyOutcome.Conflict);
        }

        if (record.Status == "Completed" && !string.IsNullOrWhiteSpace(record.ResultJson))
        {
            return new IdempotencyClaim(
                IdempotencyOutcome.Replay,
                ResultJson: record.ResultJson,
                ResultCode: record.ResultCode);
        }

        return new IdempotencyClaim(IdempotencyOutcome.InProgress);
    }
}
