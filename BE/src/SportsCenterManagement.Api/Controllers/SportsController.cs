using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Sports;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/sports")]
[Authorize]
public sealed class SportsController(ISportService sportService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<SportPageResponse>> Search(
        [FromQuery] SportQuery query,
        CancellationToken cancellationToken)
        => Ok(await sportService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SportResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sportService.GetAsync(id, cancellationToken);
        return result.Succeeded ? Ok(result.Sport) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<SportResponse>> Create(
        [FromBody] CreateSportRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sportService.CreateAsync(request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Sport!.SportId }, result.Sport)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<SportResponse>> Update(
        Guid id,
        [FromBody] UpdateSportRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sportService.UpdateAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Sport) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/activate")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sportService.SetActiveAsync(id, true, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/deactivate")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sportService.SetActiveAsync(id, false, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Sport operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        SportErrorCodes.NotFound => StatusCodes.Status404NotFound,
        SportErrorCodes.AlreadyExists => StatusCodes.Status409Conflict,
        SportErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        SportErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}
