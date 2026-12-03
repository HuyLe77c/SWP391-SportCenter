namespace SportsCenterManagement.Application.Contracts.Sessions;

public sealed class SessionCoachResponse
{
    public Guid ClassCoachId { get; init; }
    public Guid CoachId { get; init; }
    public string EmployeeNumber { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public DateTime AssignedAt { get; init; }
}
