namespace SportsCenterManagement.Application.Contracts.Exercises;

public sealed class ExercisePageResponse
{
    public IReadOnlyCollection<ExerciseResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
