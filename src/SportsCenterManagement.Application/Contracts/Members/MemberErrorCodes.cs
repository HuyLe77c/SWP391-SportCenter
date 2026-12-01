namespace SportsCenterManagement.Application.Contracts.Members;

public static class MemberErrorCodes
{
    public const string NotFound = "MEMBER_NOT_FOUND";
    public const string AlreadyExists = "MEMBER_ALREADY_EXISTS";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
