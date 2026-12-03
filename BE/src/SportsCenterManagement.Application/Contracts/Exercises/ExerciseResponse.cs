namespace SportsCenterManagement.Application.Contracts.Exercises;

public sealed class ExerciseResponse
{
    public Guid ExerciseId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
}
