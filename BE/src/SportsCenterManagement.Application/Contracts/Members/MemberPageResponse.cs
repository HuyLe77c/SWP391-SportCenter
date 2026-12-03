namespace SportsCenterManagement.Application.Contracts.Members;

public sealed class MemberPageResponse
{
    public required IReadOnlyCollection<MemberResponse> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }
    public required int TotalPages { get; init; }
}
