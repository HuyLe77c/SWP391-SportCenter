namespace SportsCenterManagement.Application.Contracts.Auth;

public sealed class LoginResponse
{
    public required string AccessToken { get; init; }
    public required string TokenType { get; init; }
    public required DateTimeOffset ExpiresAtUtc { get; init; }
    public required string RefreshToken { get; init; }
    public required DateTimeOffset RefreshTokenExpiresAtUtc { get; init; }
    public required string UserId { get; init; }
    public required string UserName { get; init; }
    public required IReadOnlyCollection<string> Roles { get; init; }
}
