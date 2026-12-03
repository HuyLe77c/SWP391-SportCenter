namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class PtSessionPageResponse
{
    public IReadOnlyCollection<PtSessionResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
