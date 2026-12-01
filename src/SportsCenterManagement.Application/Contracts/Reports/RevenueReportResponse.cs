namespace SportsCenterManagement.Application.Contracts.Reports;

/// <summary>
/// REPORT-001. <see cref="CollectedAmount"/> is the cash flow by payment date (only
/// <c>Succeeded</c> rows), while <see cref="SalesAmount"/> is the service sold in the period,
/// measured on the order date. Both are kept apart because a sale and its payment can fall on
/// different days.
/// </summary>
public sealed class RevenueReportResponse
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";

    public decimal CollectedAmount { get; init; }
    public int SucceededCount { get; init; }
    public decimal PendingAmount { get; init; }
    public int PendingCount { get; init; }
    public decimal FailedAmount { get; init; }
    public int FailedCount { get; init; }

    public decimal SalesAmount { get; init; }
    public int SalesCount { get; init; }

    /// <summary>Days with activity in the period, one row per local calendar day.</summary>
    public IReadOnlyList<RevenueDayRow> Rows { get; init; } = [];

    public IReadOnlyList<RevenueGroupRow> ByMethod { get; init; } = [];
    public IReadOnlyList<RevenueGroupRow> ByOrderType { get; init; } = [];
}

public sealed class RevenueDayRow
{
    public DateOnly Date { get; init; }
    public decimal CollectedAmount { get; init; }
    public int SucceededCount { get; init; }
    public decimal SalesAmount { get; init; }
    public int SalesCount { get; init; }
}

public sealed class RevenueGroupRow
{
    public string Key { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public int Count { get; init; }
}
