using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Ai;

/// <summary>
/// Question sent by a signed-in member. The member identity comes from the access token,
/// never from the request body, so one member cannot read another member's data.
/// </summary>
public sealed class AiAssistantRequest
{
    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string Question { get; init; } = string.Empty;
}

public sealed class AiAssistantResponse
{
    public string Answer { get; init; } = string.Empty;
}

/// <summary>
/// Input for the coach workout suggestion. The coach identity comes from the access token;
/// the student must already belong to that coach.
/// </summary>
public sealed class AiWorkoutRecommendationRequest
{
    [Required]
    public Guid StudentId { get; init; }

    [Required]
    [StringLength(300, MinimumLength = 1)]
    public string Goal { get; init; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Level { get; init; } = string.Empty;

    [Range(20, 150)]
    public int DurationMins { get; init; }

    [Range(1, 7)]
    public int SessionsPerWeek { get; init; }

    [StringLength(500)]
    public string? HealthNotes { get; init; }
}

/// <summary>
/// Mirrors the shape the coach screen already renders before it saves a workout plan.
/// </summary>
public sealed class AiWorkoutRecommendationResponse
{
    public string Title { get; init; } = string.Empty;
    public string Level { get; init; } = string.Empty;
    public string Goal { get; init; } = string.Empty;
    public int DurationWeeks { get; init; }
    public string FocusSummary { get; init; } = string.Empty;
    public string Markdown { get; init; } = string.Empty;
    public IReadOnlyList<AiExerciseSuggestion> Exercises { get; init; } = [];
}

public sealed class AiExerciseSuggestion
{
    public string Name { get; init; } = string.Empty;
    public int Sets { get; init; }
    public string Reps { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
}
