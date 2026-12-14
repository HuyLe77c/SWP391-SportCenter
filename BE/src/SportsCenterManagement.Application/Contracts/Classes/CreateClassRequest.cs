using System.ComponentModel.DataAnnotations;

using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Contracts.Classes;

public sealed class CreateClassRequest
{
    [Required]
    public Guid SportId { get; init; }

    [StringLength(30, MinimumLength = 2)]
    public string? Code { get; init; }

    [Required]
    [StringLength(150, MinimumLength = 1)]
    public string ClassName { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; init; }

    [StringLength(50)]
    public string? Level { get; init; }

    [AllowedValues(RegistrationTypes.SingleSession, RegistrationTypes.FullCourse, RegistrationTypes.Both)]
    public string RegistrationType { get; init; } = RegistrationTypes.Both;

    [Range(1, 1000)]
    public int DefaultCapacity { get; init; }

    [Range(1, 1440)]
    public int DefaultDurationMinutes { get; init; }
}
