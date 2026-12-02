using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Exercises;

public sealed class CreateExerciseRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; init; }

    [StringLength(30)]
    public string? Code { get; init; }
}
