using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Auth;

public sealed class LoginRequest
{
    [Required]
    [StringLength(256)]
    public string Login { get; init; } = string.Empty;

    [Required]
    [StringLength(256, MinimumLength = 1)]
    public string Password { get; init; } = string.Empty;
}
