namespace SportsCenterManagement.Application.Contracts.Reports;

/// <summary>Section 15.2: the manager overview, computed from the business tables.</summary>
public sealed class DashboardResponse
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";

    public MemberMetrics Members { get; init; } = new();
    public MembershipMetrics Memberships { get; init; } = new();
    public RevenueMetrics Revenue { get; init; } = new();
    public ClassMetrics Classes { get; init; } = new();
    public BookingMetrics Bookings { get; init; } = new();
    public PtMetrics Pt { get; init; } = new();
    public CoachMetrics Coaches { get; init; } = new();

    public sealed class MemberMetrics
    {
        public int Total { get; init; }
        public int New { get; init; }
        public int Active { get; init; }
        public int Inactive { get; init; }
        public int Blocked { get; init; }
    }

    public sealed class MembershipMetrics
    {
        public int Active { get; init; }
        public int ExpiringSoon { get; init; }
        public int Expired { get; init; }
        public int SoldInPeriod { get; init; }
    }

    public sealed class RevenueMetrics
    {
        public decimal CollectedAmount { get; init; }
        public int SucceededCount { get; init; }
        public int PendingCount { get; init; }
        public int FailedCount { get; init; }
    }

    public sealed class ClassMetrics
    {
        public int TotalClasses { get; init; }
        public int Sessions { get; init; }
        public int CancelledSessions { get; init; }
        public int UpcomingSessions { get; init; }
    }

    public sealed class BookingMetrics
    {
        public int Confirmed { get; init; }
        public int Cancelled { get; init; }
        public int NoShow { get; init; }
        public decimal OccupancyRate { get; init; }
    }

    public sealed class PtMetrics
    {
        public int Sessions { get; init; }
        public int Completed { get; init; }
        public int Cancelled { get; init; }
    }

    public sealed class CoachMetrics
    {
        public int ActiveCoaches { get; init; }
        public int AssignedSessions { get; init; }
        public decimal ScheduleUtilizationRate { get; init; }
    }
}
