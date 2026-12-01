using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Auth;

public sealed class PasswordResetOptions
{
    public const string SectionName = "PasswordReset";

    [Range(5, 1440)]
    public int TokenMinutes { get; init; } = 30;

    [Required]
    [Url]
    public string ResetUrl { get; init; } = "http://localhost:5173/reset-password";
}
