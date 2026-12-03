using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Classes;

public sealed class UpdateClassRequest
{
    [StringLength(150, MinimumLength = 1)]
    public string? ClassName { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }

    [StringLength(50)]
    public string? Level { get; init; }

    [Range(1, 1000)]
    public int? DefaultCapacity { get; init; }

    [Range(1, 1440)]
    public int? DefaultDurationMinutes { get; init; }

    public Guid? SportId { get; init; }
}
