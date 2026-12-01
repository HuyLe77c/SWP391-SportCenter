namespace SportsCenterManagement.Application.Contracts.Reports;

/// <summary>
/// REPORT-002. <see cref="NewMembers"/> counts the member profile creation date, not the
/// account, as the specification requires. <see cref="RenewalRate"/> is the share of terms that
/// ended in the period and were followed by a renewal.
/// </summary>
public sealed class MemberReportResponse
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public string TimeZone { get; init; } = "Asia/Ho_Chi_Minh";

    public int TotalMembers { get; init; }
    public int NewMembers { get; init; }
    public int ActiveMembers { get; init; }
    public int InactiveMembers { get; init; }
    public int BlockedMembers { get; init; }
    public int MembersWithoutActiveMembership { get; init; }
    public int MembersExpiringSoon { get; init; }
    public int ExpiringWithinDays { get; init; }
    public int TermsEndedInPeriod { get; init; }
    public int TermsRenewed { get; init; }
    public decimal RenewalRate { get; init; }
}
