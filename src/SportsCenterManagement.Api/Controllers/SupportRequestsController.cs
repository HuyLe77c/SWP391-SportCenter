using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Support;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

/// <summary>
/// Chapter 16, section 16.2. A member sends and follows their own request; reception and
/// management list, assign, reply and move the status. The service checks ownership and the
/// assignment scope on every call.
/// </summary>
[ApiController]
[Route("api/v1/support-requests")]
[Authorize]
public sealed class SupportRequestsController(ISupportRequestService supportRequestService) : ApiControllerBase
{
    private SupportActor Actor => new()
    {
        UserId = CurrentUserId,
        IsStaff = IsStaff,
        IsCenterManager = IsCenterManager,
    };

    [HttpPost]
    public async Task<ActionResult<SupportRequestResponse>> Create(
        [FromBody] CreateSupportRequestRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supportRequestService.CreateAsync(
            request,
            Actor,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.SupportRequestId }, result.Value)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet]
    public async Task<ActionResult<SupportRequestPageResponse>> List(
        [FromQuery] SupportRequestQuery query,
        CancellationToken cancellationToken)
    {
        var result = await supportRequestService.ListAsync(query, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SupportRequestResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await supportRequestService.GetAsync(id, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/assign")]
    [Authorize(Policy = AuthorizationPolicies.SupportRequestStaff)]
    public async Task<ActionResult<SupportRequestResponse>> Assign(
        Guid id,
        [FromBody] AssignSupportRequestRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supportRequestService.AssignAsync(
            id,
            request.EmployeeId,
            Actor,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/replies")]
    public async Task<ActionResult<SupportRequestResponse>> Reply(
        Guid id,
        [FromBody] AddSupportReplyRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supportRequestService.ReplyAsync(
            id,
            request.Body,
            Actor,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("{id:guid}/status")]
    public async Task<ActionResult<SupportRequestResponse>> ChangeStatus(
        Guid id,
        [FromBody] ChangeSupportStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await supportRequestService.ChangeStatusAsync(
            id,
            request.Status,
            Actor,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
    {
        var statusCode = errorCode switch
        {
            SupportErrorCodes.NotFound => StatusCodes.Status404NotFound,
            SupportErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
            SupportErrorCodes.AssigneeNotFound => StatusCodes.Status404NotFound,
            SupportErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        };

        var title = errorCode switch
        {
            SupportErrorCodes.NotFound => "Support request not found",
            SupportErrorCodes.Forbidden => "Support request access denied",
            SupportErrorCodes.AssigneeNotFound => "Assignee not found",
            SupportErrorCodes.RequestClosed => "Support request closed",
            SupportErrorCodes.StatusInvalid => "Support status rejected",
            SupportErrorCodes.RelatedResourceInvalid => "Related record rejected",
            SupportErrorCodes.ConcurrencyConflict => "Support request changed",
            _ => "Support request rejected",
        };

        return Failure(statusCode, title, detail ?? "The support request failed.", errorCode);
    }
}
