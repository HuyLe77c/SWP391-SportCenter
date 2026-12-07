using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class CreateEmployeeRequest
{
    [StringLength(256, MinimumLength = 8)]
    public string? Password { get; init; }

    [Required]
    [StringLength(150, MinimumLength = 1)]
    public string FullName { get; init; } = string.Empty;

    [Required]
    [StringLength(20, MinimumLength = 1)]
    public string PhoneNumber { get; init; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; init; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Position { get; init; } = string.Empty;

    public DateOnly? HireDate { get; init; }

    [StringLength(30)]
    public string? Role { get; init; }

    [StringLength(450)]
    public string? UserId { get; init; }

    public CoachProfileRequest? CoachProfile { get; init; }
}
