using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Auth;

public sealed class RefreshTokenRequest
{
    [Required]
    [StringLength(512, MinimumLength = 1)]
    public string RefreshToken { get; init; } = string.Empty;
}
