using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Memberships;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public sealed class MembershipsController(IMembershipService membershipService, ICashMembershipOperations cashOperations) : ApiControllerBase
{
    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpPost("members/{memberId:guid}/memberships")]
    [Authorize(Policy = AuthorizationPolicies.MembershipAdministration)]
    public async Task<ActionResult<MembershipResponse>> Purchase(
        Guid memberId,
        [FromBody] PurchaseMembershipRequest request,
        [FromHeader(Name = "Idempotency-Key"), Required, StringLength(100, MinimumLength = 1)] string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await cashOperations.PurchaseAsync(
            memberId,
            request,
            CurrentUserId,
            RemoteIp,
            idempotencyKey,
            cancellationToken);

        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Membership!.MembershipId }, result.Membership)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("memberships/{id:guid}/renew")]
    [Authorize(Policy = AuthorizationPolicies.MembershipAdministration)]
    public async Task<ActionResult<MembershipResponse>> Renew(
        Guid id,
        [FromBody] RenewMembershipRequest request,
        [FromHeader(Name = "Idempotency-Key"), Required, StringLength(100, MinimumLength = 1)] string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await cashOperations.RenewAsync(id, request, CurrentUserId, RemoteIp, idempotencyKey, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Membership!.MembershipId }, result.Membership)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("memberships/{id:guid}/pause")]
    [Authorize(Policy = AuthorizationPolicies.MembershipAdministration)]
    public async Task<ActionResult<MembershipResponse>> Pause(
        Guid id,
        [FromBody] PauseMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var result = await membershipService.PauseAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Membership) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("memberships/{id:guid}/resume")]
    [Authorize(Policy = AuthorizationPolicies.MembershipAdministration)]
    public async Task<ActionResult<MembershipResponse>> Resume(Guid id, CancellationToken cancellationToken)
    {
        var result = await membershipService.ResumeAsync(id, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Membership) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpPost("memberships/{id:guid}/cancel")]
    [Authorize(Policy = AuthorizationPolicies.PlanAdministration)]
    public async Task<ActionResult<MembershipResponse>> Cancel(
        Guid id,
        [FromBody] CancelMembershipRequest request,
        CancellationToken cancellationToken)
    {
        var result = await membershipService.CancelAsync(id, request, CurrentUserId, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Membership) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("memberships/{id:guid}")]
    public async Task<ActionResult<MembershipResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await membershipService.GetAsync(id, CurrentUserId, IsStaff, cancellationToken);
        return result.Succeeded ? Ok(result.Membership) : ToProblem(result.ErrorCode, result.Detail);
    }

    /// <summary>Section 20.5.4: the staff-wide membership list, filtered and paged.</summary>
    [HttpGet("memberships")]
    [Authorize(Policy = AuthorizationPolicies.MembershipAdministration)]
    public async Task<ActionResult<MembershipListResponse>> List(
        [FromQuery] MembershipQuery query,
        CancellationToken cancellationToken)
        => Ok(await membershipService.ListAsync(query, cancellationToken));

    /// <summary>Section 20.5.4: the signed-in member's own memberships.</summary>
    [HttpGet("memberships/my")]
    public async Task<ActionResult<MembershipListResponse>> ListMine(
        [FromQuery] MembershipQuery query,
        CancellationToken cancellationToken)
    {
        var result = await membershipService.ListMineAsync(query, CurrentUserId, cancellationToken);
        return result.Succeeded
            ? Ok(result.List)
            : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("members/{memberId:guid}/memberships")]
    public async Task<ActionResult<MembershipListResponse>> List(
        Guid memberId,
        [FromQuery] int page,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        if (!IsStaff && !await membershipService.OwnsMemberAsync(memberId, CurrentUserId, cancellationToken))
        {
            return Failure(
                StatusCodes.Status403Forbidden,
                "Membership operation failed",
                "You can only read your own memberships.",
                MembershipErrorCodes.Forbidden);
        }

        return Ok(await membershipService.ListForMemberAsync(
            memberId,
            page == 0 ? 1 : page,
            pageSize == 0 ? 20 : pageSize,
            CurrentUserId,
            IsStaff,
            cancellationToken));
    }

    [HttpGet("members/{memberId:guid}/entitlement")]
    public async Task<ActionResult<EntitlementResponse>> Entitlement(
        Guid memberId,
        [FromQuery] string? benefitType,
        CancellationToken cancellationToken)
    {
        if (!IsStaff && !await membershipService.OwnsMemberAsync(memberId, CurrentUserId, cancellationToken))
        {
            return Failure(
                StatusCodes.Status403Forbidden,
                "Membership operation failed",
                "You can only read your own entitlement.",
                MembershipErrorCodes.Forbidden);
        }

        return Ok(await membershipService.CheckEntitlementAsync(memberId, benefitType, cancellationToken));
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
        => Failure(StatusFor(errorCode), "Membership operation failed", detail ?? "The request failed.", errorCode);


    private static int StatusFor(string? errorCode) => errorCode switch
    {
        MembershipErrorCodes.PlanNotFound => StatusCodes.Status404NotFound,
        MembershipErrorCodes.MembershipNotFound => StatusCodes.Status404NotFound,
        MembershipErrorCodes.MemberNotFound => StatusCodes.Status404NotFound,
        MembershipErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        MembershipErrorCodes.AmountMismatch or MembershipErrorCodes.IdempotencyKeyReused
            or MembershipErrorCodes.IdempotencyInProgress => StatusCodes.Status409Conflict,
        MembershipErrorCodes.PlanInactive => StatusCodes.Status409Conflict,
        MembershipErrorCodes.PlanCodeExists => StatusCodes.Status409Conflict,
        MembershipErrorCodes.MembershipAlreadyActive => StatusCodes.Status409Conflict,
        MembershipErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        MembershipErrorCodes.MemberInactive => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
