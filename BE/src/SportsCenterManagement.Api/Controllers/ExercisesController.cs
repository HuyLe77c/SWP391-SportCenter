using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Exercises;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/exercises")]
[Authorize]
public sealed class ExercisesController(IExerciseService exerciseService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<ExercisePageResponse>> Search(
        [FromQuery] ExerciseQuery query,
        CancellationToken cancellationToken)
        => Ok(await exerciseService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ExerciseResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await exerciseService.GetAsync(id, cancellationToken);
        return result.Succeeded ? Ok(result.Exercise!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.ExerciseAdministration)]
    public async Task<ActionResult<ExerciseResponse>> Create(
        [FromBody] CreateExerciseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await exerciseService.CreateAsync(request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Exercise!.ExerciseId }, result.Exercise)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.ExerciseAdministration)]
    public async Task<ActionResult<ExerciseResponse>> Update(
        Guid id,
        [FromBody] UpdateExerciseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await exerciseService.UpdateAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Exercise!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/activate")]
    [Authorize(Policy = AuthorizationPolicies.ExerciseAdministration)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await exerciseService.SetActiveAsync(id, true, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/deactivate")]
    [Authorize(Policy = AuthorizationPolicies.ExerciseAdministration)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await exerciseService.SetActiveAsync(id, false, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Exercise operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        ExerciseErrorCodes.NotFound => StatusCodes.Status404NotFound,
        ExerciseErrorCodes.AlreadyExists => StatusCodes.Status409Conflict,
        ExerciseErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}
