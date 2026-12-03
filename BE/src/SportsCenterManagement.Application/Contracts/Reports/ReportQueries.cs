namespace SportsCenterManagement.Application.Contracts.Reports;

/// <summary>
/// Every report accepts a calendar window in the centre timezone (Asia/Ho_Chi_Minh).
/// <c>from</c> and <c>to</c> are inclusive local dates; the service converts them to the
/// matching UTC half-open interval. Omitted values default to the current local month.
/// </summary>
public sealed class ReportPeriodQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}

public sealed class DashboardQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}

public sealed class RevenueReportQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public string? Method { get; init; }
    public string? Status { get; init; }
    public Guid? ReceivedByEmployeeId { get; init; }
    public Guid? MemberId { get; init; }

    /// <summary>Service group: <c>Membership</c> or <c>PTService</c>.</summary>
    public string? OrderType { get; init; }
}

public sealed class ClassBookingReportQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public Guid? ClassId { get; init; }
    public Guid? SportId { get; init; }
}

public sealed class CoachReportQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }

    /// <summary>A manager may narrow the report to one coach; a coach is always scoped to themselves.</summary>
    public Guid? CoachId { get; init; }
}
