using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Auth;

public sealed class ForgotPasswordRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; init; } = string.Empty;
}
