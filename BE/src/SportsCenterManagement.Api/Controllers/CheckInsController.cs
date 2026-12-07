using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.CheckIns;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/check-ins")]
[Authorize(Policy = AuthorizationPolicies.FrontDeskOperations)]
public sealed class CheckInsController(ICheckInService checkInService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Bookings of a local day with their check-in state (defaults to today).</summary>
    [HttpGet("today")]
    public async Task<ActionResult<CheckInDayResponse>> Today(
        [FromQuery] DateOnly? date,
        CancellationToken cancellationToken)
        => Ok(await checkInService.GetDayAsync(date, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<CheckInResponse>> CheckIn(
        [FromBody] CheckInRequest request,
        CancellationToken cancellationToken)
    {
        var result = await checkInService.CheckInAsync(
            request,
            CurrentUserId,
            RemoteIp,
            cancellationToken);

        return result.Succeeded ? Ok(result.CheckIn) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(
            StatusFor(errorCode),
            "Check-in failed",
            detail ?? "The request failed.",
            errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        CheckInErrorCodes.MemberBlocked => StatusCodes.Status403Forbidden,
        CheckInErrorCodes.MembershipNotFound or CheckInErrorCodes.MembershipExpired
            or CheckInErrorCodes.MembershipSuspended or CheckInErrorCodes.MembershipCancelled
            or CheckInErrorCodes.BenefitInvalid or CheckInErrorCodes.InsufficientCredit
            or CheckInErrorCodes.SessionCancelled => StatusCodes.Status422UnprocessableEntity,
        CheckInErrorCodes.NotFound => StatusCodes.Status404NotFound,
        CheckInErrorCodes.SessionNotFound => StatusCodes.Status404NotFound,
        CheckInErrorCodes.NotConfirmed => StatusCodes.Status422UnprocessableEntity,
        CheckInErrorCodes.WindowClosed => StatusCodes.Status422UnprocessableEntity,
        CheckInErrorCodes.Locked => StatusCodes.Status409Conflict,
        CheckInErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
