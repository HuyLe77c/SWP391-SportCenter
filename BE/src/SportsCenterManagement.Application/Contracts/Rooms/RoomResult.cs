namespace SportsCenterManagement.Application.Contracts.Rooms;

public sealed class RoomResult
{
    private RoomResult(RoomResponse? room, string? errorCode, string? detail)
    {
        Room = room;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Room is not null;
    public RoomResponse? Room { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static RoomResult Success(RoomResponse room) => new(room, null, null);

    public static RoomResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}

