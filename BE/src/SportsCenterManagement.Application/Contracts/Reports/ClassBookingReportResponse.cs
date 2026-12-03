namespace SportsCenterManagement.Application.Contracts.Reports;

/// <summary>
/// REPORT-004. Occupancy uses confirmed bookings over the capacity of sessions that were not
/// cancelled; attendance uses Present + Late over the confirmed bookings of those sessions. Both
/// rates are percentages and never exceed 100. The schema has no waitlist status yet, so
/// <see cref="WaitlistedBookings"/> stays 0.
/// </summary>
public sealed class ClassBookingReportResponse
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";

    public int TotalClasses { get; init; }
    public int TotalSessions { get; init; }
    public int CancelledSessions { get; init; }
    public int UpcomingSessions { get; init; }

    public int Capacity { get; init; }
    public int ConfirmedBookings { get; init; }
    public int CancelledBookings { get; init; }
    public int WaitlistedBookings { get; init; }
    public int PresentCount { get; init; }
    public int LateCount { get; init; }
    public int EligibleBookings { get; init; }

    public decimal OccupancyRate { get; init; }
    public decimal AttendanceRate { get; init; }

    public IReadOnlyList<ClassBookingRow> ByClass { get; init; } = [];
}

public sealed class ClassBookingRow
{
    public Guid ClassId { get; init; }
    public string ClassName { get; init; } = string.Empty;
    public int Sessions { get; init; }
    public int Capacity { get; init; }
    public int ConfirmedBookings { get; init; }
    public decimal OccupancyRate { get; init; }
    public decimal AttendanceRate { get; init; }
}
