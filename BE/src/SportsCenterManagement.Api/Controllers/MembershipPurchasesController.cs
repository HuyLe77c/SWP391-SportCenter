using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Filters;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/memberships")]
public sealed class MembershipPurchasesController(IMembershipPurchaseService purchases) : ApiControllerBase
{
    [HttpPost("purchase")]
    [TypeFilter(typeof(IdempotencyFilter))]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PaymentResponse>> Start(StartMembershipPurchaseRequest request,CancellationToken cancellationToken)
    {
        var result=await purchases.StartAsync(request,CurrentUserId,Request.Headers["Idempotency-Key"].ToString(),HttpContext.Connection.RemoteIpAddress?.ToString(),cancellationToken);
        return result.Succeeded?StatusCode(StatusCodes.Status201Created,result.Payment):Failure(PaymentProblemMapping.StatusFor(result.ErrorCode),"Membership purchase failed",result.Detail!,result.ErrorCode);
    }

    [HttpPost("{id:guid}/renew-online")]
    [TypeFilter(typeof(IdempotencyFilter))]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PaymentResponse>> StartRenewal(
        Guid id,
        [FromBody] StartMembershipRenewalRequest request,
        CancellationToken cancellationToken)
    {
        var result = await purchases.StartRenewalAsync(
            id,
            request,
            CurrentUserId,
            IsStaff,
            Request.Headers["Idempotency-Key"].ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, result.Payment)
            : Failure(
                PaymentProblemMapping.StatusFor(result.ErrorCode),
                "Membership renewal failed",
                result.Detail!,
                result.ErrorCode);
    }
}
