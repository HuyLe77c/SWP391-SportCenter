namespace SportsCenterManagement.Application.Contracts.Classes;

public sealed class ClassResponse
{
    public Guid ClassId { get; init; }
    public string ClassNumber { get; init; } = string.Empty;
    public Guid SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public bool SportIsActive { get; init; }
    public required string RegistrationType { get; init; }
    public string ClassName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string? Level { get; init; }
    public int DefaultCapacity { get; init; }
    public int DefaultDurationMinutes { get; init; }
    public string Status { get; init; } = string.Empty;
    public int SessionCount { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}
