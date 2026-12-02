namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class WorkoutPlanResult
{
    private WorkoutPlanResult(WorkoutPlanResponse? plan, string? errorCode, string? detail)
    {
        Plan = plan;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Plan is not null;
    public WorkoutPlanResponse? Plan { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static WorkoutPlanResult Success(WorkoutPlanResponse plan) => new(plan, null, null);
    public static WorkoutPlanResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
