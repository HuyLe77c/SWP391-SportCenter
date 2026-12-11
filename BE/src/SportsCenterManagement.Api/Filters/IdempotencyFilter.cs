using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Domain.Authorization;
using SportsCenterManagement.Infrastructure.Payments;

namespace SportsCenterManagement.Api.Filters;

/// <summary>
/// Section 20.8 applied at the HTTP boundary: the key, the user, the path and a hash of the
/// request are stored before the action runs. A replay returns the stored status and body, a
/// mismatched payload or an unfinished request is refused, and a failed action releases the
/// key so the client may correct its input.
/// </summary>
public sealed class IdempotencyFilter(IdempotencyStore store) : IAsyncActionFilter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        var key = request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(key))
        {
            await next();
            return;
        }

        var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.HttpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        var body = JsonSerializer.Serialize(context.ActionArguments.Where(pair => pair.Value is not CancellationToken)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary(pair => pair.Key, pair => pair.Value), JsonOptions);
        var payload = $"{request.Method}:{request.Path}{request.QueryString}:{body}";
        var claim = await store.ClaimAsync(
            userId,
            request.Path,
            key,
            IdempotencyStore.Hash(payload),
            context.HttpContext.RequestAborted);

        switch (claim.Outcome)
        {
            case IdempotencyOutcome.Replay:
                if (request.Path.Equals(new PathString("/api/v1/memberships/purchase"))
                    || (request.Path.Value?.StartsWith("/api/v1/memberships/", StringComparison.OrdinalIgnoreCase) == true
                        && request.Path.Value.EndsWith("/renew-online", StringComparison.OrdinalIgnoreCase)))
                {
                    var cached = JsonSerializer.Deserialize<SportsCenterManagement.Application.Contracts.Payments.PaymentResponse>(claim.ResultJson!, JsonOptions);
                    if (cached is { Method: "BankTransfer" })
                    {
                        var payments = context.HttpContext.RequestServices.GetRequiredService<SportsCenterManagement.Application.Interfaces.IPaymentService>();
                        var isStaff = context.HttpContext.User.IsInRole(BusinessRoles.CenterManager)
                            || context.HttpContext.User.IsInRole(BusinessRoles.Receptionist)
                            || context.HttpContext.User.IsInRole(BusinessRoles.Coach);
                        var current = await payments.GetAsync(cached.PaymentId, userId, isStaff, context.HttpContext.RequestAborted);
                        context.Result = current.Succeeded ? new ObjectResult(current.Payment) { StatusCode = claim.ResultCode ?? 200 }
                            : new ObjectResult(new ProblemDetails { Status = 409, Title = "The original payment is unavailable." }) { StatusCode = 409 };
                        return;
                    }
                }
                context.Result = new ContentResult
                {
                    Content = claim.ResultJson,
                    ContentType = "application/json",
                    StatusCode = claim.ResultCode ?? StatusCodes.Status200OK,
                };
                return;
            case IdempotencyOutcome.Conflict:
                context.Result = Refused(
                    IdempotencyErrorCodes.KeyReused,
                    "The Idempotency-Key was already used with a different request.");
                return;
            case IdempotencyOutcome.InProgress:
                context.Result = Refused(
                    IdempotencyErrorCodes.InProgress,
                    "A request with this Idempotency-Key is still being processed.");
                return;
        }

        var executed = await next();

        if (executed.Exception is not null && !executed.ExceptionHandled)
        {
            await store.ReleaseAsync(claim, context.HttpContext.RequestAborted);
            return;
        }

        var statusCode = executed.Result is ObjectResult result
            ? result.StatusCode ?? StatusCodes.Status200OK
            : StatusCodes.Status200OK;

        if (statusCode is >= 200 and < 300)
        {
            var value = (executed.Result as ObjectResult)?.Value;
            var json = value is null
                ? "null"
                : JsonSerializer.Serialize(value, value.GetType(), JsonOptions);
            await store.CompleteAsync(claim, statusCode, json, context.HttpContext.RequestAborted);
            return;
        }

        await store.ReleaseAsync(claim, context.HttpContext.RequestAborted);
    }

    private static async Task<string> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        request.EnableBuffering();
        using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync(cancellationToken);
        request.Body.Position = 0;
        return body;
    }

    private static ObjectResult Refused(string code, string detail)
        => new(new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Idempotency conflict",
            Detail = detail,
            Extensions = { ["code"] = code },
        })
        {
            StatusCode = StatusCodes.Status409Conflict,
            ContentTypes = { "application/problem+json" },
        };
}
