namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class EmployeePageResponse
{
    public IReadOnlyCollection<EmployeeResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
