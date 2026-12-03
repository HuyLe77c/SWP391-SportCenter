using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Audit;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

/// <summary>
/// Chapter 22.6 read side. Section 3.2.2 and the permission matrix allow a Center Manager to read
/// the audit log; nobody may edit or delete an entry, so this controller has only a list endpoint.
/// </summary>
[ApiController]
[Route("api/v1/audit-logs")]
[Authorize]
public sealed class AuditLogsController(IAuditLogService auditLogService) : ApiControllerBase
{
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.AuditLogRead)]
    public async Task<ActionResult<AuditLogPageResponse>> List(
        [FromQuery] AuditLogQuery query,
        CancellationToken cancellationToken)
        => Ok(await auditLogService.ListAsync(query, cancellationToken));
}
