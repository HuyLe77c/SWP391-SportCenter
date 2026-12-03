namespace SportsCenterManagement.Application.Contracts.Auth;

public static class AuthErrorCodes
{
    public const string InvalidCredentials = "AUTH_INVALID_CREDENTIALS";
    public const string AccountLocked = "AUTH_ACCOUNT_LOCKED";
    public const string AccountDisabled = "AUTH_ACCOUNT_DISABLED";
    public const string TokenExpired = "AUTH_TOKEN_EXPIRED";
    public const string RefreshTokenInvalid = "AUTH_REFRESH_INVALID";
    public const string ResetTokenInvalid = "AUTH_RESET_TOKEN_INVALID";
    public const string ResetCodeInvalid = "AUTH_RESET_CODE_INVALID";
    public const string ResetCodeExpired = "AUTH_RESET_CODE_EXPIRED";
    public const string ResetCodeAttempts = "AUTH_RESET_CODE_ATTEMPTS";
    public const string AccountNotFound = "AUTH_ACCOUNT_NOT_FOUND";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string SelfOperationForbidden = "AUTH_SELF_OPERATION_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
}
