namespace SportsCenterManagement.Application.Contracts.Reports;

/// <summary>
/// REPORT-005. Coaching time counts completed sessions only; schedule utilization compares the
/// assigned, non-cancelled minutes with the centre's 06:00–22:00 opening window over the period.
/// This report is not a payroll input.
/// </summary>
public sealed class CoachReportResponse
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";
    public Guid? ReportedCoachId { get; init; }

    public int ActiveCoachCount { get; init; }
    public int AssignedClassSessions { get; init; }
    public int AssignedPTSessions { get; init; }
    public int CompletedSessions { get; init; }
    public int CancelledSessions { get; init; }
    public int TotalCoachingMinutes { get; init; }
    public decimal ScheduleUtilizationRate { get; init; }

    public IReadOnlyList<CoachMetricRow> Coaches { get; init; } = [];
}

public sealed class CoachMetricRow
{
    public Guid CoachId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public int AssignedClassSessions { get; init; }
    public int AssignedPTSessions { get; init; }
    public int CompletedSessions { get; init; }
    public int CancelledSessions { get; init; }
    public int CoachingMinutes { get; init; }
    public decimal UtilizationRate { get; init; }
}
