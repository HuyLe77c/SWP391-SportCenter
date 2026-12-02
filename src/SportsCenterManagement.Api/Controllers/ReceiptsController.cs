using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/receipts")]
[Authorize]
public sealed class ReceiptsController(IPaymentService paymentService) : ApiControllerBase
{
    /// <summary>PAY-005: the internal receipt issued for a successful payment.</summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ReceiptResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await paymentService.GetReceiptAsync(id, CurrentUserId, IsStaff, cancellationToken);
        return result.Succeeded
            ? Ok(result.Receipt!)
            : Failure(
                PaymentProblemMapping.StatusFor(result.ErrorCode),
                PaymentProblemMapping.TitleFor(result.ErrorCode),
                result.Detail ?? "The request failed.",
                result.ErrorCode);
    }
}
