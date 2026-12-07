using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Api.Filters;
using SportsCenterManagement.Application.Contracts.Payments;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Payments.SePay;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/webhooks/sepay")]
public sealed class SePayWebhooksController(ISePayPaymentService service, SePaySignatureValidator validator, IOptions<SePayOptions> options) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpPost]
    [AllowAnonymous]
    [ProviderWebhookResponse]
    [RequestSizeLimit(65536)]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled) return StatusCode(503, new { success = false });
        if (Request.ContentType is null || !Request.ContentType.Split(';')[0].Trim().Equals("application/json", StringComparison.OrdinalIgnoreCase))
            return StatusCode(415, new { success = false });
        if (Request.ContentLength > 65536) return StatusCode(413, new { success = false });
        using var buffer = new MemoryStream();
        var chunk = new byte[4096];
        int count;
        while ((count = await Request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + count > 65536) return StatusCode(413, new { success = false });
            await buffer.WriteAsync(chunk.AsMemory(0, count), cancellationToken);
        }
        var body = buffer.ToArray();
        if (!validator.IsValid(body, Request.Headers["X-SePay-Signature"], Request.Headers["X-SePay-Timestamp"], DateTimeOffset.UtcNow))
            return Unauthorized(new { success = false });
        SePayWebhookRequest? payload;
        try
        {
            using var document = JsonDocument.Parse(body);
            // Reject duplicate keys rather than interpreting two differing amounts or IDs.
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || document.RootElement.EnumerateObject().Select(x => x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != document.RootElement.EnumerateObject().Count())
                return BadRequest(new { success = false });
            payload = JsonSerializer.Deserialize<SePayWebhookRequest>(body, JsonOptions);
        }
        catch (JsonException) { return BadRequest(new { success = false }); }
        if (payload is null) return BadRequest(new { success = false });
        // SePay's signed connectivity probe uses id=0. Acknowledge it without
        // entering the financial processor or consuming a real transaction ID.
        if (payload.Id == 0 && SePayPaymentService.IsValid(new SePayWebhookRequest
        {
            Id = 1, Gateway = payload.Gateway, TransactionDate = payload.TransactionDate,
            AccountNumber = payload.AccountNumber, SubAccount = payload.SubAccount,
            Code = payload.Code, Content = payload.Content, TransferType = payload.TransferType,
            TransferAmount = payload.TransferAmount, ReferenceCode = payload.ReferenceCode,
        })) return Ok(new { success = true });
        if (!SePayPaymentService.IsValid(payload)) return BadRequest(new { success = false });
        var result = await service.ProcessAsync(payload, Convert.ToHexString(SHA256.HashData(body)), cancellationToken);
        return result.Accepted ? Ok(new { success = true }) : StatusCode(503, new { success = false });
    }
}
