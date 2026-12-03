namespace SportsCenterManagement.Application.Contracts.Auth;

public sealed class LoginResult
{
    private LoginResult(LoginResponse? response, string? errorCode)
    {
        Response = response;
        ErrorCode = errorCode;
    }

    public bool Succeeded => Response is not null;
    public LoginResponse? Response { get; }
    public string? ErrorCode { get; }

    public static LoginResult Success(LoginResponse response) => new(response, null);

    public static LoginResult InvalidCredentials() => new(null, AuthErrorCodes.InvalidCredentials);

    public static LoginResult AccountLocked() => new(null, AuthErrorCodes.AccountLocked);

    public static LoginResult AccountDisabled() => new(null, AuthErrorCodes.AccountDisabled);

    public static LoginResult InvalidRefreshToken() => new(null, AuthErrorCodes.RefreshTokenInvalid);
}
