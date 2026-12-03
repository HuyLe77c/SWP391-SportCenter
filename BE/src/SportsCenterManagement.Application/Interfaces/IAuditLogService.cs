using SportsCenterManagement.Application.Contracts.Audit;

namespace SportsCenterManagement.Application.Interfaces;

/// <summary>
/// Read-only access to the audit trail. Chapter 22.6 forbids editing or deleting an audit row, so
/// this contract deliberately has no write method; the trail is written by <c>AuditWriter</c>.
/// </summary>
public interface IAuditLogService
{
    Task<AuditLogPageResponse> ListAsync(AuditLogQuery query, CancellationToken cancellationToken = default);
}
