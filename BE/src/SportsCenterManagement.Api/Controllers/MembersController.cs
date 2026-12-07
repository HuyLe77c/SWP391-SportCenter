using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Contracts.Members;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Domain.Authorization;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/members")]
[Authorize]
public sealed class MembersController(IMemberService memberService) : ApiControllerBase
{
    private MemberActor Actor => new(
        CurrentUserId,
        User.IsInRole(BusinessRoles.CenterManager),
        User.IsInRole(BusinessRoles.CenterManager) || User.IsInRole(BusinessRoles.Receptionist));

    private string? RemoteIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.MemberAdministration)]
    public async Task<ActionResult<MemberPageResponse>> Search(
        [FromQuery] MemberQuery query,
        CancellationToken cancellationToken)
        => Ok(await memberService.SearchAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MemberResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await memberService.GetAsync(id, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Member) : ToProblem(result);
    }

    /// <summary>Section 6.7 / MEMBER-005: one paged group of the member history.</summary>
    [HttpGet("{id:guid}/history")]
    [ProducesResponseType<MemberHistoryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MemberHistoryResponse>> History(
        Guid id,
        [FromQuery] MemberHistoryQuery query,
        CancellationToken cancellationToken)
    {
        var result = await memberService.GetHistoryAsync(id, query, Actor, cancellationToken);
        return result.Succeeded ? Ok(result.Response) : ToProblem(result);
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.MemberAdministration)]
    public async Task<ActionResult<MemberResponse>> Create(
        [FromBody] CreateMemberRequest request,
        CancellationToken cancellationToken)
    {
        var result = await memberService.CreateAsync(request, Actor, RemoteIp, cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetById), new { id = result.Member!.MemberId }, result.Member)
            : ToProblem(result);
    }

    [HttpPatch("{id:guid}")]
    public async Task<ActionResult<MemberResponse>> Update(
        Guid id,
        [FromBody] UpdateMemberRequest request,
        CancellationToken cancellationToken)
    {
        var result = await memberService.UpdateAsync(id, request, Actor, RemoteIp, cancellationToken);
        return result.Succeeded ? Ok(result.Member) : ToProblem(result);
    }

    /// <summary>Cấp tài khoản đăng nhập; Manager có thể nhập mật khẩu hoặc gửi email đặt mật khẩu.</summary>
    [HttpPost("{id:guid}/account")]
    [Authorize(Policy = AuthorizationPolicies.MemberAdministration)]
    public async Task<ActionResult<MemberResponse>> ProvisionAccount(
        Guid id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ProvisionMemberAccountRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await memberService.ProvisionAccountAsync(id, Actor, RemoteIp, request, cancellationToken);
        return result.Succeeded ? Ok(result.Member) : ToProblem(result);
    }

    [HttpPost("{id:guid}/block")]
    [Authorize(Policy = AuthorizationPolicies.MemberBlocking)]
    public async Task<IActionResult> Block(
        Guid id,
        [FromBody] BlockMemberRequest request,
        CancellationToken cancellationToken)
    {
        var result = await memberService.BlockAsync(id, request.Reason, Actor, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result);
    }

    [HttpPost("{id:guid}/activate")]
    [Authorize(Policy = AuthorizationPolicies.MemberBlocking)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await memberService.ActivateAsync(id, Actor, RemoteIp, cancellationToken);
        return result.Succeeded ? NoContent() : ToProblem(result);
    }

    private ObjectResult ToProblem(MemberResult result)
        => Failure(StatusFor(result.ErrorCode), "Member operation failed", result.Detail ?? "The request failed.", result.ErrorCode);

    private ObjectResult ToProblem(MemberHistoryResult result)
        => Failure(StatusFor(result.ErrorCode), "Member operation failed", result.Detail ?? "The request failed.", result.ErrorCode);

    private ObjectResult ToProblem(OperationResult result)
        => Failure(StatusFor(result.ErrorCode), "Member operation failed", result.Detail ?? "The request failed.", result.ErrorCode);

    private static int StatusFor(string? errorCode) => errorCode switch
    {
        MemberErrorCodes.NotFound => StatusCodes.Status404NotFound,
        MemberErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        MemberErrorCodes.AlreadyExists => StatusCodes.Status409Conflict,
        MemberErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
