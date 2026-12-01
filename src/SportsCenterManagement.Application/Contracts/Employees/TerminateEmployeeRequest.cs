using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class TerminateEmployeeRequest
{
    [StringLength(12)]
    public string? Status { get; init; }

    [Required]
    [StringLength(500, MinimumLength = 3)]
    public string Reason { get; init; } = string.Empty;
}
