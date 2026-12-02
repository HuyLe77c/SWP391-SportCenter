using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/orders")]
[Authorize]
public sealed class OrdersController(IOrderService orderService) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpPost]
    public async Task<ActionResult<OrderResponse>> Create(
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        var idempotencyKey = Request.Headers["Idempotency-Key"].ToString();
        var result = await orderService.CreateAsync(
            request,
            CurrentUserId,
            IsStaff,
            RemoteIp,
            string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
            cancellationToken);

        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Order!.OrderId }, result.Order)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await orderService.GetAsync(id, CurrentUserId, IsStaff, cancellationToken);
        return result.Succeeded ? Ok(result.Order!) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(
            PaymentProblemMapping.StatusFor(errorCode),
            PaymentProblemMapping.TitleFor(errorCode),
            detail ?? "The request failed.",
            errorCode);
}
