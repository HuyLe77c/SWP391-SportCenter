using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Authorize(Roles=BusinessRoles.Member)]
[Route("api/v1/members/me/profile-change")]
[EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
public sealed class MemberProfileChangesController(IMemberProfileChangeService changes) : ApiControllerBase
{
    [HttpPost("request")]
    public async Task<IActionResult> RequestChange(RequestProfileChange request,CancellationToken cancellationToken)
    {
        var result=await changes.RequestAsync(CurrentUserId!,request,cancellationToken);
        return result.Succeeded?Accepted(new{requiresVerification=true,expiresInSeconds=600}):ToProblem(result);
    }
    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm(ConfirmProfileChange request,CancellationToken cancellationToken)
    {
        var result=await changes.ConfirmAsync(CurrentUserId!,request.Code,cancellationToken);
        return result.Succeeded?NoContent():ToProblem(result);
    }
    private ObjectResult ToProblem(OperationResult result)=>Failure(result.ErrorCode switch
    {
        MemberErrorCodes.Forbidden=>403,MemberErrorCodes.AlreadyExists or MemberErrorCodes.ConcurrencyConflict=>409,
        "PROFILE_CHANGE_CODE_INVALID"=>422,_=>400,
    },"Profile verification failed",result.Detail!,result.ErrorCode);
}
