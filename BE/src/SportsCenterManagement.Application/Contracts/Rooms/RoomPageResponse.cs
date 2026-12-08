namespace SportsCenterManagement.Application.Contracts.Rooms;

public sealed class RoomPageResponse
{
    public IReadOnlyCollection<RoomResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}

