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
    public IReadOnlyList<AiSessionPhase> SessionStructure { get; init; } = [];
    public IReadOnlyList<AiWeekProgression> WeeklyProgression { get; init; } = [];
    public IReadOnlyList<string> SafetyNotes { get; init; } = [];
    public IReadOnlyList<string> RecoveryTips { get; init; } = [];
    public int? EstimatedCalories { get; init; }
}

public sealed class AiExerciseSuggestion
{
    public string Name { get; init; } = string.Empty;
    public int Sets { get; init; }
    public string Reps { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
    public string MuscleGroup { get; init; } = string.Empty;
    public string Equipment { get; init; } = string.Empty;
    public string Intensity { get; init; } = string.Empty;
    public string Rest { get; init; } = string.Empty;
    public string Tempo { get; init; } = string.Empty;
    public string Technique { get; init; } = string.Empty;
    public string CommonMistake { get; init; } = string.Empty;
    public string Progression { get; init; } = string.Empty;
    public string Alternative { get; init; } = string.Empty;
}

/// <summary>One part of a single session, in order: warm-up, main work, cool-down.</summary>
public sealed class AiSessionPhase
{
    public string Phase { get; init; } = string.Empty;
    public int Minutes { get; init; }
    public string Detail { get; init; } = string.Empty;
}

/// <summary>What changes in one week of the plan.</summary>
public sealed class AiWeekProgression
{
    public int Week { get; init; }
    public string Focus { get; init; } = string.Empty;
    public string LoadAdjustment { get; init; } = string.Empty;
}
