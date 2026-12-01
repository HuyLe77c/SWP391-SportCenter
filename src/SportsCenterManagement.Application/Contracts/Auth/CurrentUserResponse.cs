namespace SportsCenterManagement.Application.Contracts.Auth;

public sealed class CurrentUserResponse
{
    public required string UserId { get; init; }
    public required string UserName { get; init; }
    public required string Email { get; init; }
    public string? FullName { get; init; }
    public required string Status { get; init; }
    public required IReadOnlyCollection<string> Roles { get; init; }
    public required DateTime CreatedAt { get; init; }
}
