using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Filters;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/memberships/purchase")]
public sealed class MembershipPurchasesController(IMembershipPurchaseService purchases) : ApiControllerBase
{
    [HttpPost]
    [TypeFilter(typeof(IdempotencyFilter))]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PaymentResponse>> Start(StartMembershipPurchaseRequest request,CancellationToken cancellationToken)
    {
        var result=await purchases.StartAsync(request,CurrentUserId,Request.Headers["Idempotency-Key"].ToString(),HttpContext.Connection.RemoteIpAddress?.ToString(),cancellationToken);
        return result.Succeeded?StatusCode(StatusCodes.Status201Created,result.Payment):Failure(PaymentProblemMapping.StatusFor(result.ErrorCode),"Membership purchase failed",result.Detail!,result.ErrorCode);
    }
}
