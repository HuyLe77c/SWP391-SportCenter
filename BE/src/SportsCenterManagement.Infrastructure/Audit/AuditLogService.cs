using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Application.Contracts.Audit;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Audit;

/// <summary>
/// Chapter 22.6 read side: the manager reads the audit trail that <c>AuditWriter</c> and the
/// business services have already written. The service projects to DTOs, pages the result and
/// never changes a row. Text filters compare exactly, so matching follows the database collation
/// (case-insensitive on the default SQL Server collation) rather than a client-supplied pattern.
/// </summary>
public sealed class AuditLogService(SportsCenterDbContext db) : IAuditLogService
{
    public async Task<AuditLogPageResponse> ListAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > 100 ? 20 : query.PageSize;

        var rows =
            from change in db.ChangeHistory.AsNoTracking()
            join user in db.Users.AsNoTracking() on change.UserId equals user.Id into actors
            from actor in actors.DefaultIfEmpty()
            select new
            {
                Change = change,
                ActorEmail = actor == null ? null : actor.Email ?? actor.UserName,
            };

        if (!string.IsNullOrWhiteSpace(query.RecordType))
        {
            var recordType = query.RecordType.Trim();
            rows = rows.Where(row => row.Change.RecordType == recordType);
        }

        if (query.RecordId is { } recordId)
        {
            rows = rows.Where(row => row.Change.RecordId == recordId);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            var action = query.Action.Trim();
            rows = rows.Where(row => row.Change.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(query.ActorUserId))
        {
            var actorUserId = query.ActorUserId.Trim();
            rows = rows.Where(row => row.Change.UserId == actorUserId);
        }

        if (query.From is { } from)
        {
            var fromUtc = from.UtcDateTime;
            rows = rows.Where(row => row.Change.CreatedAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.UtcDateTime;
            rows = rows.Where(row => row.Change.CreatedAt <= toUtc);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            rows = rows.Where(row =>
                row.Change.Action.Contains(search)
                || row.Change.RecordType.Contains(search)
                || (row.Change.Reason != null && row.Change.Reason.Contains(search)));
        }

        var totalCount = await rows.CountAsync(cancellationToken);

        var items = await rows
            .OrderByDescending(row => row.Change.CreatedAt)
            .ThenByDescending(row => row.Change.ChangeId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(row => new AuditLogResponse
            {
                ChangeId = row.Change.ChangeId,
                Action = row.Change.Action,
                RecordType = row.Change.RecordType,
                RecordId = row.Change.RecordId,
                ActorUserId = row.Change.UserId,
                ActorEmail = row.ActorEmail,
                Reason = row.Change.Reason,
                IpAddress = row.Change.IpAddress,
                BeforeJson = row.Change.BeforeJson,
                AfterJson = row.Change.AfterJson,
                CreatedAt = row.Change.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return new AuditLogPageResponse
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
        };
    }
}
