using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Payments;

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

    /// <summary>Waits for a verified payment status change, for up to 20 seconds.</summary>
    [HttpGet("{id:guid}/changes")]
    public async Task<ActionResult<PaymentResponse>> WaitForChange(
        Guid id,
        [FromServices] PaymentStatusNotifier notifier,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        // Subscribe before reading so a commit between the read and wait is not lost.
        using var subscription = notifier.Subscribe(id);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        var result = await paymentService.GetAsync(id, CurrentUserId, IsStaff, cancellationToken);
        while (result.Succeeded && result.Payment!.Status == "Pending" && !deadline.IsCancellationRequested)
        {
            try
            {
                // Recheck the database for expiry and settlements on another API instance.
                await Task.WhenAny(subscription.Changed, Task.Delay(TimeSpan.FromSeconds(1), deadline.Token))
                    .WaitAsync(deadline.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { break; }
            result = await paymentService.GetAsync(id, CurrentUserId, IsStaff, cancellationToken);
            // A notification is only a wake-up hint; the database remains authoritative.
            if (subscription.Changed.IsCompleted) break;
        }
        cancellationToken.ThrowIfCancellationRequested();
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
