using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Contracts.Common;
using SportsCenterManagement.Application.Interfaces;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Identity;

public sealed partial class IdentityAuthService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    JwtTokenIssuer tokenIssuer,
    RefreshTokenService refreshTokens,
    IEmailSender emailSender,
    IOptions<PasswordResetOptions> passwordResetOptions,
    AuditWriter auditWriter,
    SportsCenterDbContext db,
    ILogger<IdentityAuthService> logger) : IAuthService
{
    private const string PasswordMismatchError = "PasswordMismatch";
    private const string InvalidTokenError = "InvalidToken";

    private readonly PasswordResetOptions _passwordReset = passwordResetOptions.Value;

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByNameAsync(request.Login)
            ?? await userManager.FindByEmailAsync(request.Login);
        if (user is null || user.AccountStatus != "Active" || !user.EmailConfirmed)
        {
            return LoginResult.InvalidCredentials();
        }

        var signInResult = await signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);
        if (!signInResult.Succeeded)
        {
            return LoginResult.InvalidCredentials();
        }

        var roles = await userManager.GetRolesAsync(user);
        var refreshToken = await refreshTokens.IssueAsync(user.Id, cancellationToken);
        return LoginResult.Success(tokenIssuer.Create(user, roles.ToArray(), refreshToken));
    }

    public async Task<LoginResult> RefreshAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var issued = await refreshTokens.RotateAsync(request.RefreshToken, cancellationToken);
        if (issued is null)
        {
            return LoginResult.InvalidRefreshToken();
        }

        var user = await userManager.FindByIdAsync(issued.UserId);
        if (user is null || user.AccountStatus != "Active" || !user.EmailConfirmed)
        {
            await refreshTokens.RevokeAllAsync(issued.UserId, cancellationToken);
            return LoginResult.InvalidRefreshToken();
        }

        var roles = await userManager.GetRolesAsync(user);
        return LoginResult.Success(tokenIssuer.Create(user, roles.ToArray(), issued));
    }

    public async Task LogoutAsync(
        string userId,
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await refreshTokens.RevokeAsync(request.RefreshToken, userId, cancellationToken);
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || user.AccountStatus != "Active")
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user);
        var fullName = await db.Members
            .Where(member => member.UserId == userId)
            .Select(member => member.FullName)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await db.Employees
                .Where(employee => employee.UserId == userId)
                .Select(employee => employee.FullName)
                .FirstOrDefaultAsync(cancellationToken);

        return new CurrentUserResponse
        {
            UserId = user.Id,
            UserName = user.UserName ?? user.Id,
            Email = user.Email ?? string.Empty,
            FullName = fullName,
            Status = user.AccountStatus,
            Roles = roles.ToArray(),
            CreatedAt = DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc),
        };
    }

    public async Task<OperationResult> ChangePasswordAsync(
        string userId,
        ChangePasswordRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var user = await userManager.FindByIdAsync(userId);
        if (user is null || user.AccountStatus != "Active")
        {
            return OperationResult.Failure(
                AuthErrorCodes.InvalidCredentials,
                "The current account is not available.");
        }

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            return OperationResult.Failure(
                AuthErrorCodes.ValidationError,
                "The new password must differ from the current password.");
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (result.Succeeded)
        {
            await auditWriter.TryWriteAsync(
                user.Id,
                "ChangePassword",
                "User",
                TargetId(user.Id),
                "Password changed by the account owner.",
                ipAddress,
                cancellationToken: cancellationToken);
            await TryRevokeRefreshTokensAsync(user.Id, cancellationToken);
            return OperationResult.Success();
        }

        if (result.Errors.Any(error => error.Code == PasswordMismatchError))
        {
            return OperationResult.Failure(
                AuthErrorCodes.InvalidCredentials,
                "The current password is invalid.");
        }

        return OperationResult.Failure(
            AuthErrorCodes.ValidationError,
            string.Join(" ", result.Errors.Select(error => error.Description)));
    }

    public async Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null || user.AccountStatus != "Active" || !user.EmailConfirmed)
        {
            return;
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var recipient = user.Email ?? email.Trim();
        var link = $"{_passwordReset.ResetUrl}?email={Uri.EscapeDataString(recipient)}&token={Uri.EscapeDataString(token)}";
        var body = $"Open this link to choose a new password. The link expires in {_passwordReset.TokenMinutes} minutes."
            + Environment.NewLine
            + Environment.NewLine
            + link;

        try
        {
            await emailSender.SendAsync(recipient, "Reset your Sports Center password", body, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogEmailFailure(logger, exception, recipient);
        }
    }

    public async Task<OperationResult> ResetPasswordAsync(
        ResetPasswordRequest request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || user.AccountStatus != "Active")
        {
            return InvalidResetToken();
        }

        var result = await userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(error => error.Code == InvalidTokenError)
                ? InvalidResetToken()
                : OperationResult.Failure(
                    AuthErrorCodes.ValidationError,
                    string.Join(" ", result.Errors.Select(error => error.Description)));
        }

        await auditWriter.TryWriteAsync(
            user.Id,
            "ResetPassword",
            "User",
            TargetId(user.Id),
            "Password reset with a single-use email token.",
            ipAddress,
            cancellationToken: cancellationToken);
        await TryRevokeRefreshTokensAsync(user.Id, cancellationToken);
        return OperationResult.Success();
    }

    private static OperationResult InvalidResetToken()
        => OperationResult.Failure(AuthErrorCodes.ResetTokenInvalid, "The reset request is invalid or has expired.");

    private static Guid? TargetId(string userId)
        => Guid.TryParse(userId, out var recordId) ? recordId : null;

    private async Task TryRevokeRefreshTokensAsync(string userId, CancellationToken cancellationToken)
    {
        try
        {
            await refreshTokens.RevokeAllAsync(userId, cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            LogRevocationFailure(logger, exception, userId);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Could not revoke refresh tokens for user {UserId}.")]
    private static partial void LogRevocationFailure(ILogger logger, Exception exception, string userId);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Could not deliver the password reset email for {Recipient}.")]
    private static partial void LogEmailFailure(ILogger logger, Exception exception, string recipient);
}
