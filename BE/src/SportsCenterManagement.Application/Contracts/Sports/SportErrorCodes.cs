namespace SportsCenterManagement.Application.Contracts.Sports;

public static class SportErrorCodes
{
    public const string NotFound = "SPORT_NOT_FOUND";
    public const string AlreadyExists = "SPORT_ALREADY_EXISTS";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
