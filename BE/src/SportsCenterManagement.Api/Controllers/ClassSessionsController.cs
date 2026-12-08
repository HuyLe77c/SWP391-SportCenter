using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Sessions;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/class-sessions")]
[Authorize]
public sealed class ClassSessionsController(IClassSessionService sessionService) : ApiControllerBase
{
    private SessionScope Scope => IsStaff
        ? SessionScope.Staff
        : IsCoach
            ? SessionScope.Coach
            : SessionScope.Member;

    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<SessionPageResponse>> Search(
        [FromQuery] SessionQuery query,
        CancellationToken cancellationToken)
        => Ok(await sessionService.SearchAsync(query, Scope, CurrentUserId, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SessionResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sessionService.GetAsync(id, Scope, CurrentUserId, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<SessionResponse>> Create(
        [FromBody] CreateSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sessionService.CreateAsync(request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Session!.SessionId }, result.Session)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<SessionResponse>> Update(
        Guid id,
        [FromBody] UpdateSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sessionService.UpdateAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/reschedule")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<SessionResponse>> Reschedule(
        Guid id,
        [FromBody] RescheduleSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sessionService.RescheduleAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<SessionResponse>> Cancel(
        Guid id,
        [FromBody] CancelSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sessionService.CancelAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/assign-coach")]
    [Authorize(Policy = AuthorizationPolicies.ScheduleAdministration)]
    public async Task<ActionResult<SessionResponse>> AssignCoach(
        Guid id,
        [FromBody] AssignCoachRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sessionService.AssignCoachAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Class session operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        SessionErrorCodes.NotFound => StatusCodes.Status404NotFound,
        SessionErrorCodes.ClassNotFound => StatusCodes.Status404NotFound,
        SessionErrorCodes.CoachNotFound => StatusCodes.Status404NotFound,
        SessionErrorCodes.RoomNotFound => StatusCodes.Status404NotFound,
        SessionErrorCodes.ClassArchived => StatusCodes.Status409Conflict,
        SessionErrorCodes.CoachNotAvailable => StatusCodes.Status409Conflict,
        SessionErrorCodes.CoachTimeConflict => StatusCodes.Status409Conflict,
        SessionErrorCodes.CoachAlreadyAssigned => StatusCodes.Status409Conflict,
        SessionErrorCodes.RoomTimeConflict => StatusCodes.Status409Conflict,
        SessionErrorCodes.HasBookings => StatusCodes.Status409Conflict,
        SessionErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        SessionErrorCodes.Cancelled => StatusCodes.Status422UnprocessableEntity,
        SessionErrorCodes.Closed => StatusCodes.Status422UnprocessableEntity,
        SessionErrorCodes.InPast => StatusCodes.Status422UnprocessableEntity,
        SessionErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}
