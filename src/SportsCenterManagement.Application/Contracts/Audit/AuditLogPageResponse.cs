namespace SportsCenterManagement.Application.Contracts.Audit;

public sealed class AuditLogPageResponse
{
    public IReadOnlyList<AuditLogResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
