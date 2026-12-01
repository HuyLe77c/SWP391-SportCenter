using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Contracts.PT;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/pt/sessions")]
[Authorize]
public sealed class PtSessionsController(IPtSessionService ptSessionService) : ApiControllerBase
{
    private PtSessionActor Actor => new(CurrentUserId, IsStaff);

    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpPost]
    public async Task<ActionResult<PtSessionResponse>> Create(
        [FromBody] CreatePTSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ptSessionService.CreateAsync(request, Actor, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Session!.PTSessionId }, result.Session)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("my")]
    public async Task<ActionResult<PtSessionPageResponse>> My(
        [FromQuery] PtSessionQuery query,
        CancellationToken cancellationToken)
    {
        var result = await ptSessionService.ListMineAsync(query, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Page) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PtSessionResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await ptSessionService.GetAsync(id, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("/api/v1/pt/availability")]
    public async Task<ActionResult<PtAvailabilityResponse>> Availability(
        [FromQuery] Guid coachId,
        [FromQuery] DateOnly date,
        [FromQuery] int? durationMinutes,
        CancellationToken cancellationToken)
    {
        var result = await ptSessionService.GetAvailabilityAsync(
            coachId,
            date,
            durationMinutes,
            cancellationToken);

        return result.Succeeded ? Ok(result.Availability) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<PtSessionResponse>> Cancel(
        Guid id,
        [FromBody] CancelPTSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ptSessionService.CancelAsync(id, request, Actor, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<PtSessionResponse>> Complete(
        Guid id,
        [FromBody] CompletePTSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ptSessionService.CompleteAsync(id, request, Actor, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/noshow")]
    public async Task<ActionResult<PtSessionResponse>> NoShow(
        Guid id,
        [FromBody] NoShowPTSessionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ptSessionService.MarkNoShowAsync(id, request, Actor, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(
            StatusFor(errorCode),
            "PT session operation failed",
            detail ?? "The request failed.",
            errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        PtErrorCodes.NotFound => StatusCodes.Status404NotFound,
        PtErrorCodes.CoachNotFound => StatusCodes.Status404NotFound,
        PtErrorCodes.MembershipNotFound => StatusCodes.Status404NotFound,
        PtErrorCodes.CoachNotAvailable => StatusCodes.Status409Conflict,
        PtErrorCodes.SlotUnavailable => StatusCodes.Status409Conflict,
        PtErrorCodes.CoachTimeConflict => StatusCodes.Status409Conflict,
        PtErrorCodes.TimeConflict => StatusCodes.Status409Conflict,
        PtErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        PtErrorCodes.MemberBlocked => StatusCodes.Status403Forbidden,
        PtErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        PtErrorCodes.InPast => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.AlreadyCancelled => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.AlreadyCompleted => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.Started => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.NotStarted => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.CancellationExpired => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.MembershipExpired => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.MembershipSuspended => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.MembershipCancelled => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.BenefitInvalid => StatusCodes.Status422UnprocessableEntity,
        PtErrorCodes.InsufficientCredit => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status400BadRequest,
    };
}
