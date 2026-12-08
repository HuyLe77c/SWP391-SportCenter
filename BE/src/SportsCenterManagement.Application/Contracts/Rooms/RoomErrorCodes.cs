namespace SportsCenterManagement.Application.Contracts.Rooms;

public static class RoomErrorCodes
{
    public const string NotFound = "ROOM_NOT_FOUND";
    public const string AlreadyExists = "ROOM_ALREADY_EXISTS";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}

