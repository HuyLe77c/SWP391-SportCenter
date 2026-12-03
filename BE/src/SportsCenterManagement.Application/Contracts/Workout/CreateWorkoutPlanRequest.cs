using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class CreateWorkoutPlanRequest
{
    [Required]
    public string Name { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Goal { get; init; }

    [Required]
    public DateOnly StartDate { get; init; }

    public DateOnly? EndDate { get; init; }

    public bool Active { get; init; }

    public bool VisibleToMember { get; init; }

    public string? Notes { get; init; }

    [Required]
    public Guid MemberId { get; init; }

    [StringLength(2000)]
    public string? ItemsJson { get; init; }
}
