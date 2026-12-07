using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/payments")]
[Authorize]
public sealed class PaymentsController(IPaymentService paymentService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpPost]
    [EnableRateLimiting(RateLimitingExtensions.BusinessWritePolicy)]
    public async Task<ActionResult<PaymentResponse>> Create(
        [FromBody] CreatePaymentRequest request,
        CancellationToken cancellationToken)
    {
        var idempotencyKey = Request.Headers["Idempotency-Key"].ToString();
        var result = await paymentService.CreateAsync(
            request,
            CurrentUserId,
            IsStaff,
            RemoteIp,
            string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
            cancellationToken);

        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Payment!.PaymentId }, result.Payment)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet]
    public async Task<ActionResult<PaymentPageResponse>> List(
        [FromQuery] PaymentQuery query,
        CancellationToken cancellationToken)
        => Ok(await paymentService.ListAsync(query, CurrentUserId, IsStaff, cancellationToken));

    [HttpGet("sepay-events")]
    [Authorize(Roles = "CenterManager")]
    public async Task<ActionResult<SePayEventPageResponse>> SePayEvents(
        [FromQuery] SePayEventQuery query,
        [FromServices] ISePayPaymentService service,
        CancellationToken cancellationToken)
        => Ok(await service.ListEventsAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await paymentService.GetAsync(id, CurrentUserId, IsStaff, cancellationToken);
        return result.Succeeded ? Ok(result.Payment!) : ToProblem(result.ErrorCode, result.Detail);
    }

    /// <summary>PAY-002: a receptionist or manager records the cash the centre received.</summary>
    [HttpPost("{id:guid}/cash-confirmation")]
    [Authorize(Policy = AuthorizationPolicies.PaymentOperations)]
    public async Task<ActionResult<PaymentResponse>> ConfirmCash(
        Guid id,
        [FromBody] CashConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await paymentService.ConfirmCashAsync(
            id,
            request,
            CurrentUserId,
            IsStaff,
            RemoteIp,
            cancellationToken);

        return result.Succeeded ? Ok(result.Payment!) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(
            PaymentProblemMapping.StatusFor(errorCode),
            PaymentProblemMapping.TitleFor(errorCode),
            detail ?? "The request failed.",
            errorCode);
}
