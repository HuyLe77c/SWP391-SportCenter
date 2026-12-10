using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Ai;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/ai")]
[Authorize]
public sealed class AiController(IAiAssistantService aiAssistant, IEmployeeService employeeService) : ApiControllerBase
{
    /// <summary>Answers a signed-in member's question with data from that member's own records.</summary>
    [HttpPost("assistant")]
    [Authorize(Roles = BusinessRoles.Member)]
    public async Task<ActionResult<AiAssistantResponse>> Assistant(
        [FromBody] AiAssistantRequest request,
        CancellationToken cancellationToken)
    {
        var result = await aiAssistant.AskAsync(CurrentUserId!, request.Question, cancellationToken);
        return result.Succeeded
            ? Ok(result.Value!)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    /// <summary>Builds a workout suggestion for a student the signed-in coach already trains.</summary>
    [HttpPost("workout-recommendation")]
    [Authorize(Policy = AuthorizationPolicies.WorkoutPlanAdministration)]
    public async Task<ActionResult<AiWorkoutRecommendationResponse>> WorkoutRecommendation(
        [FromBody] AiWorkoutRecommendationRequest request,
        CancellationToken cancellationToken)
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

        var result = await aiAssistant.RecommendWorkoutAsync(coachId.Value, request, cancellationToken);
        return result.Succeeded
            ? Ok(result.Value!)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "AI request failed", detail ?? "The request failed.", errorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        AiErrorCodes.Disabled or AiErrorCodes.UpstreamUnavailable or AiErrorCodes.InvalidOutput
            => StatusCodes.Status503ServiceUnavailable,
        AiErrorCodes.RateLimited => StatusCodes.Status429TooManyRequests,
        AiErrorCodes.MemberNotFound or AiErrorCodes.StudentNotFound => StatusCodes.Status404NotFound,
        AiErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };
}
