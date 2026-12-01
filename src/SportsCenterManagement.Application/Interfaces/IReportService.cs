using SportsCenterManagement.Application.Contracts.Reports;

namespace SportsCenterManagement.Application.Interfaces;

/// <summary>Chapter 15: dashboard and REPORT-001..005, always computed from the business tables.</summary>
public interface IReportService
{
    Task<ReportResult<DashboardResponse>> GetDashboardAsync(
        DashboardQuery query,
        CancellationToken cancellationToken = default);

    Task<ReportResult<RevenueReportResponse>> GetRevenueAsync(
        RevenueReportQuery query,
        CancellationToken cancellationToken = default);

    Task<ReportResult<MemberReportResponse>> GetMembersAsync(
        ReportPeriodQuery query,
        CancellationToken cancellationToken = default);

    Task<ReportResult<MembershipReportResponse>> GetMembershipsAsync(
        ReportPeriodQuery query,
        CancellationToken cancellationToken = default);

    Task<ReportResult<ClassBookingReportResponse>> GetClassesAsync(
        ClassBookingReportQuery query,
        CancellationToken cancellationToken = default);

    Task<ReportResult<CoachReportResponse>> GetCoachesAsync(
        CoachReportQuery query,
        string? actorUserId,
        bool isCenterManager,
        CancellationToken cancellationToken = default);
}
