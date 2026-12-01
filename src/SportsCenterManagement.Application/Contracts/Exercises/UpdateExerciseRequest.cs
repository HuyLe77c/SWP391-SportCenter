using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Exercises;

public sealed class UpdateExerciseRequest
{
    [StringLength(100, MinimumLength = 1)]
    public string? Name { get; init; }

    [StringLength(1000)]
    public string? Description { get; init; }
}
