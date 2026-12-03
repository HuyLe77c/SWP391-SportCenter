using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class UpdateWorkoutPlanRequest
{
    [StringLength(150, MinimumLength = 1)]
    public string? Name { get; init; }

    [StringLength(500)]
    public string? Goal { get; init; }

    public DateOnly? StartDate { get; init; }

    public DateOnly? EndDate { get; init; }

    [StringLength(10)]
    public string? Status { get; init; }

    public bool? Active { get; init; }

    public bool? VisibleToMember { get; init; }

    [StringLength(2000)]
    public string? Notes { get; init; }

    public string? ItemsJson { get; init; }
}