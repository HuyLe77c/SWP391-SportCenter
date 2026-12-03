namespace SportsCenterManagement.Application.Contracts.Sessions;

public sealed class SessionPageResponse
{
    public IReadOnlyCollection<SessionResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
