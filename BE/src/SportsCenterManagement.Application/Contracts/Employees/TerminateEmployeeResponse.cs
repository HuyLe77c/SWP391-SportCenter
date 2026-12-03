namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class FutureAssignment
{
    public Guid Id { get; init; }
    public DateTime StartAt { get; init; }
}

public sealed class TerminateEmployeeResponse
{
    public string Status { get; init; } = string.Empty;
    public IReadOnlyCollection<FutureAssignment> FutureClassSessions { get; init; } = [];
    public IReadOnlyCollection<FutureAssignment> FuturePtSessions { get; init; } = [];
}
