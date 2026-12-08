using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Workout;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/workout-plans")]
[Authorize]
public sealed class WorkoutPlansController(IWorkoutPlanService workoutPlanService, IEmployeeService employeeService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<WorkoutPlanPageResponse>> List(
        [FromQuery] WorkoutPlanQuery query,
        CancellationToken cancellationToken)
    {
        if (User.IsInRole(BusinessRoles.Member))
        {
            return Ok(await workoutPlanService.ListForMemberAsync(query, CurrentUserId!, cancellationToken));
        }

        var coachId = await ResolveCoachIdAsync(cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        return Ok(await workoutPlanService.ListAsync(query, coachId.Value, cancellationToken));
    }

    private async Task<Guid?> ResolveCoachIdAsync(CancellationToken cancellationToken)
        => await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<WorkoutPlanResponse>> Create(
        [FromBody] CreateWorkoutPlanRequest request,
        CancellationToken cancellationToken)
    {
        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        var result = await workoutPlanService.CreateAsync(request, coachId.Value, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Plan!.WorkoutPlanId }, result.Plan)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<WorkoutPlanResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (User.IsInRole(BusinessRoles.Member))
        {
            var memberResult = await workoutPlanService.GetForMemberAsync(id, CurrentUserId!, cancellationToken);
            return memberResult.Succeeded ? Ok(memberResult.Plan!) : ToProblem(memberResult.ErrorCode, memberResult.Detail);
        }

        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        var result = await workoutPlanService.GetAsync(id, coachId.Value, cancellationToken);
        return result.Succeeded ? Ok(result.Plan!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<WorkoutPlanResponse>> Update(
        Guid id,
        [FromBody] UpdateWorkoutPlanRequest request,
        CancellationToken cancellationToken)
    {
        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        var result = await workoutPlanService.UpdateAsync(id, request, coachId.Value, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Plan!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<WorkoutPlanResponse>> Replace(
        Guid id,
        [FromBody] UpdateWorkoutPlanRequest request,
        CancellationToken cancellationToken)
    {
        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        var result = await workoutPlanService.UpdateAsync(id, request, coachId.Value, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Plan!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/evaluate")]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<WorkoutPlanResponse>> Evaluate(Guid id, [FromBody] EvaluateMemberRequest request, CancellationToken cancellationToken)
    {
        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        var result = await workoutPlanService.EvaluateAsync(id, request, coachId.Value, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Plan!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/evaluation")]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<WorkoutPlanResponse>> EvaluateAlias(Guid id, [FromBody] EvaluateMemberRequest request, CancellationToken cancellationToken)
        => await Evaluate(id, request, cancellationToken);

    [HttpPost("{id:guid}/archive")]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<WorkoutPlanResponse>> Archive(Guid id, CancellationToken cancellationToken)
    {
        var coachId = await employeeService.GetEmployeeIdFromUserIdAsync(CurrentUserId!, cancellationToken);
        if (coachId is null)
        {
            return ToProblem(WorkoutPlanErrorCodes.CoachNotAnEmployee, "The current user is not an employee.");
        }

        var result = await workoutPlanService.ArchiveAsync(id, coachId.Value, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Plan!) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Workout plan operation failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        WorkoutPlanErrorCodes.NotFound or WorkoutPlanErrorCodes.MemberNotFound or WorkoutPlanErrorCodes.CoachNotFound or WorkoutPlanErrorCodes.CoachNotAnEmployee
            => StatusCodes.Status404NotFound,
        WorkoutPlanErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        WorkoutPlanErrorCodes.Archived => StatusCodes.Status409Conflict,
        WorkoutPlanErrorCodes.StatusTransitionInvalid => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
