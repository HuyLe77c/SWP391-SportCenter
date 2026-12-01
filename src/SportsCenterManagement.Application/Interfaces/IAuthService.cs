using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;

namespace SportsCenterManagement.Application.Interfaces;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task<LoginResult> RefreshAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default);

    Task LogoutAsync(string userId, RefreshTokenRequest request, CancellationToken cancellationToken = default);

    Task<CurrentUserResponse?> GetCurrentUserAsync(string userId, CancellationToken cancellationToken = default);

    Task<OperationResult> ChangePasswordAsync(
        string userId,
        ChangePasswordRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default);

    Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default);

    Task<OperationResult> ResetPasswordAsync(
        ResetPasswordRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default);
}
