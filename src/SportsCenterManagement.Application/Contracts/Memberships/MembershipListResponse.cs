namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class MembershipListResponse
{
    public IReadOnlyCollection<MembershipResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
