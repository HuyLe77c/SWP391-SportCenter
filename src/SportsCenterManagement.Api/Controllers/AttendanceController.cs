using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Contracts.Attendance;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/class-sessions/{sessionId:guid}/attendance")]
[Authorize]
public sealed class AttendanceController(IAttendanceService attendanceService) : ApiControllerBase
{
    private AttendanceActor Actor => new(CurrentUserId, IsStaff);

    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<SessionAttendanceResponse>> Get(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var result = await attendanceService.GetForSessionAsync(sessionId, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost]
    public async Task<ActionResult<SessionAttendanceResponse>> Record(
        Guid sessionId,
        [FromBody] RecordAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await attendanceService.RecordAsync(
            sessionId,
            request,
            Actor,
            RemoteIp,
            cancellationToken);

        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(
            StatusFor(errorCode),
            "Attendance operation failed",
            detail ?? "The request failed.",
            errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        AttendanceErrorCodes.SessionNotFound => StatusCodes.Status404NotFound,
        AttendanceErrorCodes.BookingNotFound => StatusCodes.Status404NotFound,
        AttendanceErrorCodes.Duplicate => StatusCodes.Status409Conflict,
        AttendanceErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        AttendanceErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        AttendanceErrorCodes.SessionCancelled => StatusCodes.Status422UnprocessableEntity,
        AttendanceErrorCodes.SessionClosed => StatusCodes.Status422UnprocessableEntity,
        AttendanceErrorCodes.BookingCancelled => StatusCodes.Status422UnprocessableEntity,
        AttendanceErrorCodes.Locked => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status400BadRequest,
    };
}
