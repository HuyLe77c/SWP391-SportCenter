using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SportsCenterManagement.Api.Configurations;
using SportsCenterManagement.Application.Contracts.Auth;
using SportsCenterManagement.Application.Interfaces;

namespace SportsCenterManagement.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(IAuthService authService) : ApiControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.LoginPolicy)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        if (!result.Succeeded)
        {
            var (statusCode, detail) = result.ErrorCode switch
            {
                AuthErrorCodes.AccountLocked => (
                    StatusCodes.Status403Forbidden,
                    "The account is locked. Try again later."),
                AuthErrorCodes.AccountDisabled => (
                    StatusCodes.Status403Forbidden,
                    "The account is disabled."),
                _ => (
                    StatusCodes.Status401Unauthorized,
                    "The login or password is invalid."),
            };

            return Failure(statusCode, "Authentication failed", detail, result.ErrorCode);
        }

        return Ok(result.Response);
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
    [ProducesResponseType<RegisterMemberResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegisterMemberResponse>> Register(
        [FromBody] RegisterMemberRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.RegisterMemberAsync(
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        if (!result.Succeeded)
        {
            var statusCode = result.ErrorCode == RegisterErrorCodes.ValidationError
                ? StatusCodes.Status400BadRequest
                : StatusCodes.Status409Conflict;

            return Failure(
                statusCode,
                "Registration failed",
                result.Detail ?? "The account could not be registered.",
                result.ErrorCode);
        }

        return StatusCode(StatusCodes.Status201Created, result.Member);
    }

    [HttpPost("register/verify")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyRegistration(
        [FromBody] VerifyRegistrationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.VerifyRegistrationAsync(
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        if (result.Succeeded)
        {
            return NoContent();
        }

        return Failure(
            StatusCodes.Status400BadRequest,
            "Registration verification failed",
            result.Detail ?? "The code could not be verified.",
            result.ErrorCode);
    }

    [HttpPost("register/resend")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResendRegistrationCode(
        [FromBody] ResendRegistrationCodeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ResendRegistrationCodeAsync(
            request.Email,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        if (result.Succeeded)
        {
            return Accepted();
        }

        return Failure(
            StatusCodes.Status400BadRequest,
            "Resending the code failed",
            result.Detail ?? "The code could not be resent.",
            result.ErrorCode);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RefreshPolicy)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Refresh(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(request, cancellationToken);
        if (!result.Succeeded)
        {
            return Failure(
                StatusCodes.Status401Unauthorized,
                "Token refresh failed",
                "The refresh token is invalid or expired.",
                result.ErrorCode);
        }

        return Ok(result.Response);
    }

    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Failure(
                StatusCodes.Status401Unauthorized,
                "Authentication failed",
                "The current account is not available.",
                AuthErrorCodes.InvalidCredentials);
        }

        await authService.LogoutAsync(userId, request, cancellationToken);
        return NoContent();
    }

    [HttpGet("me")]
    [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken cancellationToken)
    {
        var user = await FindCurrentUserAsync(cancellationToken);
        if (user is null)
        {
            return Failure(
                StatusCodes.Status401Unauthorized,
                "Authentication failed",
                "The current account is not available.",
                AuthErrorCodes.InvalidCredentials);
        }

        return Ok(user);
    }

    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        if (userId is null)
        {
            return Failure(
                StatusCodes.Status401Unauthorized,
                "Authentication failed",
                "The current account is not available.",
                AuthErrorCodes.InvalidCredentials);
        }

        var result = await authService.ChangePasswordAsync(
            userId,
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);
        if (result.Succeeded)
        {
            return NoContent();
        }

        var statusCode = result.ErrorCode == AuthErrorCodes.InvalidCredentials
            ? StatusCodes.Status401Unauthorized
            : StatusCodes.Status400BadRequest;

        return Failure(
            statusCode,
            "Password change failed",
            result.Detail ?? "The password could not be changed.",
            result.ErrorCode);
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        await authService.ForgotPasswordAsync(request.Email, cancellationToken);
        return Accepted();
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ResetPasswordAsync(
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);
        if (result.Succeeded)
        {
            return NoContent();
        }

        return Failure(
            StatusCodes.Status400BadRequest,
            "Password reset failed",
            result.Detail ?? "The password could not be reset.",
            result.ErrorCode);
    }

    [HttpPost("reset-password/code")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.RecoveryPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetPasswordWithCode(
        [FromBody] ResetPasswordWithCodeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authService.ResetPasswordWithCodeAsync(
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);
        if (result.Succeeded)
        {
            return NoContent();
        }

        return Failure(
            StatusCodes.Status400BadRequest,
            "Password reset failed",
            result.Detail ?? "The password could not be reset.",
            result.ErrorCode);
    }

    private async Task<CurrentUserResponse?> FindCurrentUserAsync(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId;
        return userId is null
            ? null
            : await authService.GetCurrentUserAsync(userId, cancellationToken);
    }
}
