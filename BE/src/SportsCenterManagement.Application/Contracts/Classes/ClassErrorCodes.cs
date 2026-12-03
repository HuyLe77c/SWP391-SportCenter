namespace SportsCenterManagement.Application.Contracts.Classes;

public static class ClassErrorCodes
{
    public const string NotFound = "CLASS_NOT_FOUND";
    public const string AlreadyExists = "CLASS_ALREADY_EXISTS";
    public const string SportNotFound = "SPORT_NOT_FOUND";
    public const string SportInactive = "SPORT_INACTIVE";
    public const string Archived = "CLASS_ARCHIVED";
    public const string Incomplete = "CLASS_INCOMPLETE";
    public const string InvalidStatusTransition = "CLASS_INVALID_STATUS_TRANSITION";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
