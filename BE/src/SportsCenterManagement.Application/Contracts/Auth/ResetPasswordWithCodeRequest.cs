using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Auth;

/// <summary>Password reset with the six-digit code emailed by forgot-password.</summary>
public sealed class ResetPasswordWithCodeRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(6, MinimumLength = 6)]
    public string Code { get; init; } = string.Empty;

    [Required]
    [StringLength(256, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}