using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SportsCenterManagement.Application.Contracts.Bookings;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Api.Configurations;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/bookings")]
[Authorize]
public sealed class BookingsController(IBookingService bookingService) : ApiControllerBase
{
    private BookingActor Actor => new(CurrentUserId, IsStaff);

    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpPost]
    [EnableRateLimiting(RateLimitingExtensions.BusinessWritePolicy)]
    public async Task<ActionResult<BookingResponse>> Create(
        [FromBody] CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.CreateAsync(request, Actor, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Booking!.BookingId }, result.Booking)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("course/{classId:guid}")]
    [Authorize(Roles = "Member")]
    [EnableRateLimiting(RateLimitingExtensions.BusinessWritePolicy)]
    public async Task<ActionResult<CourseBookingResponse>> BookCourse(
        Guid classId, CancellationToken cancellationToken)
    {
        var result = await bookingService.BookCourseAsync(classId, Actor, RemoteIp, cancellationToken);
        return result.Response is null ? ToProblem(result.ErrorCode, result.Detail) : Ok(result.Response);
    }

    [HttpPost("/api/v1/members/{memberId:guid}/bookings/course/{classId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.FrontDeskOperations)]
    [EnableRateLimiting(RateLimitingExtensions.BusinessWritePolicy)]
    public async Task<ActionResult<CourseBookingResponse>> BookCourseForMember(
        Guid memberId, Guid classId, CancellationToken cancellationToken)
    {
        var result = await bookingService.BookCourseAsync(classId, Actor, RemoteIp, cancellationToken, memberId);
        return result.Response is null ? ToProblem(result.ErrorCode, result.Detail) : Ok(result.Response);
    }

    [HttpGet("my")]
    public async Task<ActionResult<BookingPageResponse>> My(
        [FromQuery] BookingQuery query,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.ListMineAsync(query, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Page) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<BookingResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await bookingService.GetAsync(id, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Booking) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<BookingResponse>> Cancel(
        Guid id,
        [FromBody] CancelBookingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.CancelAsync(id, request, Actor, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Booking) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("/api/v1/class-sessions/{sessionId:guid}/bookings")]
    public async Task<ActionResult<BookingPageResponse>> SessionBookings(
        Guid sessionId,
        [FromQuery] BookingQuery query,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.ListForSessionAsync(sessionId, query, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Page) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("/api/v1/class-sessions/{sessionId:guid}/availability")]
    public async Task<ActionResult<SessionAvailabilityResponse>> Availability(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var result = await bookingService.GetAvailabilityAsync(sessionId, cancellationToken);
        return result.Succeeded ? Ok(result.Availability) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Booking operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        BookingErrorCodes.NotFound => StatusCodes.Status404NotFound,
        BookingErrorCodes.MemberNotFound => StatusCodes.Status404NotFound,
        BookingErrorCodes.SessionNotFound => StatusCodes.Status404NotFound,
        BookingErrorCodes.ClassNotFound => StatusCodes.Status404NotFound,
        BookingErrorCodes.MembershipNotFound => StatusCodes.Status404NotFound,
        BookingErrorCodes.Duplicate => StatusCodes.Status409Conflict,
        BookingErrorCodes.TimeConflict => StatusCodes.Status409Conflict,
        BookingErrorCodes.SessionFull => StatusCodes.Status409Conflict,
        BookingErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        BookingErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        BookingErrorCodes.MemberBlocked => StatusCodes.Status403Forbidden,
        BookingErrorCodes.AlreadyCancelled => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.CancellationExpired => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.SessionCancelled => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.RegistrationType => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.SessionClosed => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.MembershipExpired => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.MembershipSuspended => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.MembershipCancelled => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.BenefitInvalid => StatusCodes.Status422UnprocessableEntity,
        BookingErrorCodes.InsufficientCredit => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status400BadRequest,
    };
}
