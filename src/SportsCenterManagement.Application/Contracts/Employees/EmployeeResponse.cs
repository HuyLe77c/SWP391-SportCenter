namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class EmployeeResponse
{
    public Guid EmployeeId { get; init; }
    public string EmployeeNumber { get; init; } = string.Empty;
    public string UserId { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Position { get; init; } = string.Empty;
    public DateOnly? HireDate { get; init; }
    public string Status { get; init; } = string.Empty;
    public bool IsCoach { get; init; }
    public CoachProfileResponse CoachProfile { get; init; } = new();
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}
