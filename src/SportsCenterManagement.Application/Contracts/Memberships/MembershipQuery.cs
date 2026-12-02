namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class MembershipQuery
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? Status { get; init; }
    public Guid? MemberId { get; init; }
    public Guid? PlanId { get; init; }
    public string? Search { get; init; }
}
