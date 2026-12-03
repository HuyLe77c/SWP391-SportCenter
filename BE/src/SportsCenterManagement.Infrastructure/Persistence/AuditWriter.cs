using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Infrastructure.Persistence;

public sealed partial class AuditWriter(SportsCenterDbContext db, ILogger<AuditWriter> logger)
{
    public async Task TryWriteAsync(
        string? actorUserId,
        string action,
        string recordType,
        Guid? recordId,
        string? reason,
        string? ipAddress,
        string? beforeJson = null,
        string? afterJson = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            db.ChangeHistory.Add(new ChangeRecord
            {
                UserId = actorUserId,
                Action = action,
                RecordType = recordType,
                RecordId = recordId,
                Reason = reason,
                IpAddress = ipAddress,
                BeforeJson = beforeJson,
                AfterJson = afterJson,
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            LogAuditFailure(logger, exception, action);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Could not write the {Action} audit record.")]
    private static partial void LogAuditFailure(ILogger logger, Exception exception, string action);
}
