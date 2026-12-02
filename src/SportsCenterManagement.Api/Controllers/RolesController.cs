using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Roles;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/roles")]
[Authorize]
public sealed class RolesController(IRolePermissionService rolePermissions) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Permissions of the signed-in user, used to hide modules the API would refuse.</summary>
    [HttpGet("permissions/me")]
    public async Task<ActionResult<MyRolePermissionsResponse>> MyPermissions(CancellationToken cancellationToken)
    {
        var roles = BusinessRoles.All.Where(role => User.IsInRole(role)).ToList();
        return Ok(await rolePermissions.GetForRolesAsync(roles, cancellationToken));
    }

    [HttpGet("permissions")]
    [Authorize(Policy = AuthorizationPolicies.AccountAdministration)]
    public async Task<ActionResult<RolePermissionMatrixResponse>> Permissions(CancellationToken cancellationToken)
        => Ok(await rolePermissions.GetAsync(cancellationToken));

    [HttpPut("permissions/{role}")]
    [Authorize(Policy = AuthorizationPolicies.AccountAdministration)]
    public async Task<IActionResult> Update(
        string role,
        [FromBody] UpdateRolePermissionsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await rolePermissions.SaveRoleAsync(
            role,
            request,
            CurrentUserId,
            RemoteIp,
            cancellationToken);

        if (result.Succeeded)
        {
            return NoContent();
        }

        var statusCode = result.ErrorCode switch
        {
            RolePermissionErrorCodes.RoleUnknown => StatusCodes.Status404NotFound,
            RolePermissionErrorCodes.RoleProtected => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        };

        return Failure(
            statusCode,
            "Role permissions update failed",
            result.Detail ?? "The request failed.",
            result.ErrorCode);
    }
}
