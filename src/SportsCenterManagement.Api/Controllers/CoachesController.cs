using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Coaches;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/coaches")]
[Authorize]
public sealed class CoachesController(ICoachDirectoryService coachDirectory, IEmployeeService employeeService) : ApiControllerBase
{
    /// <summary>The members the signed-in coach actually trains, from their sessions and PT bookings.</summary>
    [HttpGet("me/students")]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<CoachStudentPageResponse>> MyStudents(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return Failure(
                StatusCodes.Status404NotFound,
                "Coach profile missing",
                "The current user is not linked to an employee profile.",
                "COACH_NOT_AN_EMPLOYEE");
        }

        return Ok(await coachDirectory.GetStudentsAsync(
            coachId.Value,
            search,
            page,
            pageSize,
            cancellationToken));
    }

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
