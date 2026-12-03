namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class PlanPageResponse
{
    public IReadOnlyCollection<PlanResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
