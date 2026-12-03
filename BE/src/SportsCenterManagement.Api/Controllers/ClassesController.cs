using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Classes;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/classes")]
[Authorize]
public sealed class ClassesController(IClassService classService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<ClassPageResponse>> Search(
        [FromQuery] ClassQuery query,
        CancellationToken cancellationToken)
        => Ok(await classService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClassResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await classService.GetAsync(id, cancellationToken);
        return result.Succeeded ? Ok(result.Class) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<ClassResponse>> Create(
        [FromBody] CreateClassRequest request,
        CancellationToken cancellationToken)
    {
        var result = await classService.CreateAsync(request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Class!.ClassId }, result.Class)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<ClassResponse>> Update(
        Guid id,
        [FromBody] UpdateClassRequest request,
        CancellationToken cancellationToken)
    {
        var result = await classService.UpdateAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Class) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/publish")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<ClassResponse>> Publish(Guid id, CancellationToken cancellationToken)
    {
        var result = await classService.PublishAsync(id, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Class) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/pause")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<ClassResponse>> Pause(Guid id, CancellationToken cancellationToken)
    {
        var result = await classService.PauseAsync(id, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Class) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/archive")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<ClassResponse>> Archive(Guid id, CancellationToken cancellationToken)
    {
        var result = await classService.ArchiveAsync(id, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Class) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Class operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        ClassErrorCodes.NotFound => StatusCodes.Status404NotFound,
        ClassErrorCodes.SportNotFound => StatusCodes.Status404NotFound,
        ClassErrorCodes.AlreadyExists => StatusCodes.Status409Conflict,
        ClassErrorCodes.SportInactive => StatusCodes.Status409Conflict,
        ClassErrorCodes.Archived => StatusCodes.Status409Conflict,
        ClassErrorCodes.InvalidStatusTransition => StatusCodes.Status409Conflict,
        ClassErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        ClassErrorCodes.Incomplete => StatusCodes.Status422UnprocessableEntity,
        ClassErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}
