namespace SportsCenterManagement.Application.Contracts.Rooms;

public sealed class RoomResponse
{
    public Guid RoomId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int Capacity { get; init; }
    public string? Description { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
}

