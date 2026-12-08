using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Rooms;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/rooms")]
[Authorize]
public sealed class RoomsController(IRoomService roomService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<RoomPageResponse>> Search(
        [FromQuery] RoomQuery query,
        CancellationToken cancellationToken)
        => Ok(await roomService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RoomResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await roomService.GetAsync(id, cancellationToken);
        return result.Succeeded ? Ok(result.Room) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<RoomResponse>> Create(
        [FromBody] CreateRoomRequest request,
        CancellationToken cancellationToken)
    {
        var result = await roomService.CreateAsync(request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Room!.RoomId }, result.Room)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<RoomResponse>> Update(
        Guid id,
        [FromBody] UpdateRoomRequest request,
        CancellationToken cancellationToken)
    {
        var result = await roomService.UpdateAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Room) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/activate")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await roomService.SetActiveAsync(id, true, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/deactivate")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await roomService.SetActiveAsync(id, false, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await roomService.DeleteAsync(id, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Room operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        RoomErrorCodes.NotFound => StatusCodes.Status404NotFound,
        RoomErrorCodes.AlreadyExists => StatusCodes.Status409Conflict,
        RoomErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        RoomErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}

