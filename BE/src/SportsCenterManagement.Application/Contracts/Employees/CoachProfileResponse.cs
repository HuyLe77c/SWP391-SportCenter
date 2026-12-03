namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class CoachProfileResponse
{
    public string? Biography { get; init; }
    public string? Specialization { get; init; }
    public int? YearsOfExperience { get; init; }
    public string? Certification { get; init; }
    public bool IsPublic { get; init; }
}
