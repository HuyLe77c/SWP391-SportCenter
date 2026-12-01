using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Sports;

public sealed class CreateSportRequest
{
    [StringLength(30, MinimumLength = 2)]
    public string? Code { get; init; }

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; init; }
}
