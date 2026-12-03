using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Auth;

public sealed class ResetPasswordRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(4096, MinimumLength = 1)]
    public string Token { get; init; } = string.Empty;

    [Required]
    [StringLength(256, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}
