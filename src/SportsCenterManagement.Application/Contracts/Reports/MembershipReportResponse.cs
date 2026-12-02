namespace SportsCenterManagement.Application.Contracts.Reports;

/// <summary>
/// REPORT-003. Sold value always comes from <c>Memberships.PriceAtPurchase</c>, the snapshot
/// taken at purchase, never from the current plan price. Status counts are a snapshot of today;
/// sold and renewed counts use the period.
/// </summary>
public sealed class MembershipReportResponse
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";

    public int TotalSoldCount { get; init; }
    public decimal TotalSoldValue { get; init; }
    public int RenewedCount { get; init; }

    public int ActiveCount { get; init; }
    public int SuspendedCount { get; init; }
    public int ExpiredCount { get; init; }
    public int CancelledCount { get; init; }

    public IReadOnlyList<MembershipPlanRow> ByPlan { get; init; } = [];
}

public sealed class MembershipPlanRow
{
    public Guid PlanId { get; init; }
    public string PlanName { get; init; } = string.Empty;
    public int SoldCount { get; init; }
    public decimal SoldValue { get; init; }
}
