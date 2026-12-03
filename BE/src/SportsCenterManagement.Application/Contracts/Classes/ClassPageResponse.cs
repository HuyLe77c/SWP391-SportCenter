namespace SportsCenterManagement.Application.Contracts.Classes;

public sealed class ClassPageResponse
{
    public IReadOnlyCollection<ClassResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
