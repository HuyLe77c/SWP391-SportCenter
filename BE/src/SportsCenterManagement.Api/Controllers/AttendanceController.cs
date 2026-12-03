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
    private AttendanceActor Actor => new(CurrentUserId, IsStaff, IsCenterManager);

    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Lịch sử điểm danh của chính hội viên đang đăng nhập.</summary>
    [HttpGet("/api/v1/attendances/my")]
    public async Task<ActionResult<MemberAttendancePageResponse>> MyHistory(
        [FromQuery] MemberAttendanceQuery query,
        CancellationToken cancellationToken)
        => Ok(await attendanceService.GetMyHistoryAsync(CurrentUserId, query, cancellationToken));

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

    [HttpPatch("/api/v1/attendances/{attendanceId:guid}")]
    public async Task<ActionResult<AttendanceResponse>> Update(
        Guid attendanceId,
        [FromBody] UpdateAttendanceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await attendanceService.UpdateAsync(
            attendanceId,
            request,
            Actor,
            RemoteIp,
            cancellationToken);

        return result.Succeeded ? Ok(result.Attendance) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("/api/v1/class-sessions/{sessionId:guid}/attendance/lock")]
    public async Task<ActionResult<SessionAttendanceResponse>> Lock(
        Guid sessionId,
        [FromBody] AttendanceLockRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await attendanceService.LockAsync(
            sessionId,
            request?.Reason,
            Actor,
            RemoteIp,
            cancellationToken);

        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("/api/v1/class-sessions/{sessionId:guid}/attendance/unlock")]
    public async Task<ActionResult<SessionAttendanceResponse>> Unlock(
        Guid sessionId,
        [FromBody] AttendanceLockRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await attendanceService.UnlockAsync(
            sessionId,
            request?.Reason,
            Actor,
            RemoteIp,
            cancellationToken);

        return result.Succeeded ? Ok(result.Session) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("/api/v1/pt/sessions/{ptSessionId:guid}/attendance/lock")]
    public async Task<ActionResult<AttendanceResponse>> LockPt(
        Guid ptSessionId,
        [FromBody] AttendanceLockRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await attendanceService.LockPtAsync(
            ptSessionId,
            request?.Reason,
            Actor,
            RemoteIp,
            cancellationToken);

        return result.Succeeded ? Ok(result.Attendance) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("/api/v1/pt/sessions/{ptSessionId:guid}/attendance/unlock")]
    public async Task<ActionResult<AttendanceResponse>> UnlockPt(
        Guid ptSessionId,
        [FromBody] AttendanceLockRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await attendanceService.UnlockPtAsync(
            ptSessionId,
            request?.Reason,
            Actor,
            RemoteIp,
            cancellationToken);

        return result.Succeeded ? Ok(result.Attendance) : ToProblem(result.ErrorCode, result.Detail);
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
        AttendanceErrorCodes.NotFound => StatusCodes.Status404NotFound,
        AttendanceErrorCodes.PtSessionNotFound => StatusCodes.Status404NotFound,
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
