using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/plans")]
[Route("api/v1/membership-plans")]
[Authorize]
public sealed class PlansController(IPlanService planService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<ActionResult<PlanPageResponse>> Search(
        [FromQuery] PlanQuery query,
        CancellationToken cancellationToken)
        => Ok(await planService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PlanResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await planService.GetAsync(id, cancellationToken);
        return result.Succeeded ? Ok(result.Plan) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.PlanAdministration)]
    public async Task<ActionResult<PlanResponse>> Create(
        [FromBody] CreatePlanRequest request,
        CancellationToken cancellationToken)
    {
        var result = await planService.CreateAsync(request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Plan!.PlanId }, result.Plan)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = AuthorizationPolicies.PlanAdministration)]
    public async Task<ActionResult<PlanResponse>> Update(
        Guid id,
        [FromBody] UpdatePlanRequest request,
        CancellationToken cancellationToken)
    {
        var result = await planService.UpdateAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Plan) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Plan operation failed", detail ?? "The request failed.", errorCode);

    [HttpPost("{id:guid}/deactivate")]
    [Authorize(Policy = AuthorizationPolicies.PlanAdministration)]
    public async Task<ActionResult<PlanResponse>> Deactivate(Guid id,CancellationToken cancellationToken)
    {
        var result=await planService.UpdateAsync(id,new UpdatePlanRequest{IsActive=false},CurrentUserId,RemoteIp,cancellationToken);
        return result.Succeeded?Ok(result.Plan):ToProblem(result.ErrorCode,result.Detail);
    }

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        MembershipErrorCodes.PlanNotFound => StatusCodes.Status404NotFound,
        MembershipErrorCodes.PlanCodeExists => StatusCodes.Status409Conflict,
        MembershipErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
