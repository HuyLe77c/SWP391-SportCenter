using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Reports;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

/// <summary>
/// Chapter 15. Reports are manager-only; a coach may additionally read REPORT-005 for their own
/// employee record, and the service refuses any other coach id.
/// </summary>
[ApiController]
[Route("api/v1/reports")]
[Authorize]
public sealed class ReportsController(IReportService reportService) : ApiControllerBase
{
    [HttpGet("dashboard")]
    [Authorize(Policy = AuthorizationPolicies.ReportAccess)]
    public async Task<ActionResult<DashboardResponse>> Dashboard(
        [FromQuery] DashboardQuery query,
        CancellationToken cancellationToken)
    {
        var result = await reportService.GetDashboardAsync(query, cancellationToken);
        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("revenue")]
    [Authorize(Policy = AuthorizationPolicies.ReportAccess)]
    public async Task<ActionResult<RevenueReportResponse>> Revenue(
        [FromQuery] RevenueReportQuery query,
        CancellationToken cancellationToken)
    {
        var result = await reportService.GetRevenueAsync(query, cancellationToken);
        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("members")]
    [Authorize(Policy = AuthorizationPolicies.ReportAccess)]
    public async Task<ActionResult<MemberReportResponse>> Members(
        [FromQuery] ReportPeriodQuery query,
        CancellationToken cancellationToken)
    {
        var result = await reportService.GetMembersAsync(query, cancellationToken);
        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("memberships")]
    [Authorize(Policy = AuthorizationPolicies.ReportAccess)]
    public async Task<ActionResult<MembershipReportResponse>> Memberships(
        [FromQuery] ReportPeriodQuery query,
        CancellationToken cancellationToken)
    {
        var result = await reportService.GetMembershipsAsync(query, cancellationToken);
        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("classes")]
    [Authorize(Policy = AuthorizationPolicies.ReportAccess)]
    public async Task<ActionResult<ClassBookingReportResponse>> Classes(
        [FromQuery] ClassBookingReportQuery query,
        CancellationToken cancellationToken)
    {
        var result = await reportService.GetClassesAsync(query, cancellationToken);
        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    [HttpGet("coaches")]
    [Authorize(Policy = AuthorizationPolicies.CoachReportAccess)]
    public async Task<ActionResult<CoachReportResponse>> Coaches(
        [FromQuery] CoachReportQuery query,
        CancellationToken cancellationToken)
    {
        var result = await reportService.GetCoachesAsync(
            query,
            CurrentUserId,
            IsCenterManager,
            cancellationToken);
        return result.Succeeded ? Ok(result.Value!) : ToProblem(result.ErrorCode, result.Detail);
    }

    private ObjectResult ToProblem(string? errorCode, string? detail)
    {
        var statusCode = errorCode switch
        {
            ReportErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
            ReportErrorCodes.CoachNotFound => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest,
        };

        var title = errorCode switch
        {
            ReportErrorCodes.Forbidden => "Report access denied",
            ReportErrorCodes.CoachNotFound => "Coach not found",
            ReportErrorCodes.FilterInvalid => "Report filter rejected",
            _ => "Report period rejected",
        };

        return Failure(statusCode, title, detail ?? "The report request failed.", errorCode);
    }
}
