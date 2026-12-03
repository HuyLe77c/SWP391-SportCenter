using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class UpdateEmployeeRequest
{
    [StringLength(150, MinimumLength = 1)]
    public string? FullName { get; init; }

    [StringLength(20, MinimumLength = 1)]
    public string? PhoneNumber { get; init; }

    [EmailAddress]
    [StringLength(256)]
    public string? Email { get; init; }

    [StringLength(100, MinimumLength = 1)]
    public string? Position { get; init; }

    public DateOnly? HireDate { get; init; }

    public CoachProfileRequest? CoachProfile { get; init; }
}
