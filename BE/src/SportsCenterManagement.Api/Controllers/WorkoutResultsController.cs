using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Workout;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/workout-results")]
[Authorize]
public sealed class WorkoutResultsController(IWorkoutResultService workoutResultService, IEmployeeService employeeService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<WorkoutResultPageResponse>> List(
        [FromQuery] WorkoutResultQuery query,
        CancellationToken cancellationToken)
    {
        if (User.IsInRole(BusinessRoles.Member))
        {
            return Ok(await workoutResultService.ListForMemberAsync(query, CurrentUserId!, cancellationToken));
        }

        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        return Ok(await workoutResultService.ListAsync(query, coachId.Value, cancellationToken));
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<WorkoutResultResponse>> Record(
        [FromBody] CreateWorkoutResultRequest request,
        CancellationToken cancellationToken)
    {
        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        var result = await workoutResultService.RecordAsync(request, coachId.Value, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? Created($"/api/v1/workout-results/{result.Result!.WorkoutResultId}", result.Result)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Workout result operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        WorkoutPlanErrorCodes.NotFound or WorkoutPlanErrorCodes.MemberNotFound or WorkoutPlanErrorCodes.CoachNotFound or WorkoutPlanErrorCodes.CoachNotAnEmployee or "PT_SESSION_NOT_FOUND"
            => StatusCodes.Status404NotFound,
        WorkoutPlanErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}
