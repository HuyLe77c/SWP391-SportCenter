using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Contracts.Coaches;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/coaches")]
[Authorize]
public sealed class CoachesController(ICoachDirectoryService coachDirectory) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CoachPageResponse>> List(
        [FromQuery] CoachQuery query,
        CancellationToken cancellationToken)
        => Ok(await coachDirectory.ListAsync(
            query.Search,
            query.Page,
            query.PageSize,
            IsStaff,
            cancellationToken));

    [HttpGet("{id:guid}/availability")]
    public async Task<ActionResult<CoachAvailabilityResponse>> Availability(
        Guid id,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken cancellationToken)
    {
        var result = await coachDirectory.GetAvailabilityAsync(id, from, to, cancellationToken);
        return result.Succeeded
            ? Ok(result.Availability)
            : Failure(StatusFor(result.ErrorCode), "Coach operation failed", result.Detail ?? "The request failed.", result.ErrorCode);
    }

    [HttpGet("{id:guid}/schedule")]
    public async Task<ActionResult<CoachScheduleResponse>> Schedule(
        Guid id,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken cancellationToken)
    {
        var result = await coachDirectory.GetScheduleAsync(
            id,
            from,
            to,
            CurrentUserId,
            IsStaff,
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Schedule)
            : Failure(StatusFor(result.ErrorCode), "Coach operation failed", result.Detail ?? "The request failed.", result.ErrorCode);
    }

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        CoachErrorCodes.NotFound => StatusCodes.Status404NotFound,
        CoachErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}
