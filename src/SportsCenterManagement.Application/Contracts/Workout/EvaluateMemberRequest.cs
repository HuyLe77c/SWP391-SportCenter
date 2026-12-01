using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class EvaluateMemberRequest
{
    [StringLength(50)]
    public string? CompletionLevel { get; init; }

    [StringLength(500)]
    public string? Progress { get; init; }

    [StringLength(500)]
    public string? ImprovementAreas { get; init; }

    [StringLength(500)]
    public string? NextGoal { get; init; }

    [StringLength(2000)]
    public string? Notes { get; init; }
}