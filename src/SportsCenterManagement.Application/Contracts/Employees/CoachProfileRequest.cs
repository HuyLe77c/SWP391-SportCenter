using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class CoachProfileRequest
{
    [StringLength(4000)]
    public string? Biography { get; init; }

    [StringLength(500)]
    public string? Specialization { get; init; }

    [Range(0, 80)]
    public int? YearsOfExperience { get; init; }

    [StringLength(4000)]
    public string? Certification { get; init; }

    public bool IsPublic { get; init; }
}
