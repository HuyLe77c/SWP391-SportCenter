using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Members;

public sealed class CreateMemberRequest
{
    [Required]
    [StringLength(150, MinimumLength = 1)]
    public string FullName { get; init; } = string.Empty;

    public DateOnly? DateOfBirth { get; init; }

    [StringLength(20)]
    public string? Gender { get; init; }

    [EmailAddress]
    [StringLength(256)]
    public string? Email { get; init; }

    [Required]
    [StringLength(20, MinimumLength = 1)]
    public string PhoneNumber { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Address { get; init; }

    [StringLength(150)]
    public string? EmergencyContactName { get; init; }

    [StringLength(20)]
    public string? EmergencyContactPhone { get; init; }

    [StringLength(1000)]
    public string? Notes { get; init; }

    [StringLength(450)]
    public string? UserId { get; init; }
}
