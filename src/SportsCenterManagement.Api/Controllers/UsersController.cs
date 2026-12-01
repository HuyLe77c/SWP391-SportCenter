using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Accounts;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize]
public sealed class UsersController(IAccountService accountService) : ApiControllerBase
{
    [HttpPost("{id}/lock")]
    [Authorize(Policy = AuthorizationPolicies.AccountAdministration)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Lock(
        string id,
        [FromBody] LockAccountRequest request,
        CancellationToken cancellationToken)
        => await ExecuteAsync(accountService.LockAsync(id, request.Reason, CurrentUserId, RemoteIp, cancellationToken));

    [HttpPost("{id}/unlock")]
    [Authorize(Policy = AuthorizationPolicies.AccountAdministration)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unlock(string id, CancellationToken cancellationToken)
        => await ExecuteAsync(accountService.UnlockAsync(id, CurrentUserId, RemoteIp, cancellationToken));

    [HttpPut("{id}/roles")]
    [Authorize(Policy = AuthorizationPolicies.AccountAdministration)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ReplaceRoles(
        string id,
        [FromBody] ReplaceRolesRequest request,
        CancellationToken cancellationToken)
        => await ExecuteAsync(accountService.ReplaceRolesAsync(id, request.Roles, CurrentUserId, RemoteIp, cancellationToken));

    [HttpPost("{id}/revoke-sessions")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeSessions(string id, CancellationToken cancellationToken)
    {
        if (id != CurrentUserId && !User.IsInRole(BusinessRoles.CenterManager))
        {
            return Failure(
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "You are not allowed to revoke the sessions of another account.",
                AuthErrorCodes.Forbidden);
        }

        return await ExecuteAsync(accountService.RevokeSessionsAsync(id, CurrentUserId, RemoteIp, cancellationToken));
    }

    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    private async Task<IActionResult> ExecuteAsync(Task<OperationResult> operation)
    {
        var result = await operation;
        if (result.Succeeded)
        {
            return NoContent();
        }

        var statusCode = result.ErrorCode switch
        {
            AuthErrorCodes.AccountNotFound => StatusCodes.Status404NotFound,
            AuthErrorCodes.SelfOperationForbidden => StatusCodes.Status403Forbidden,
            AuthErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest,
        };

        return Failure(
            statusCode,
            "Account operation failed",
            result.Detail ?? "The account operation could not be completed.",
            result.ErrorCode);
    }
}
