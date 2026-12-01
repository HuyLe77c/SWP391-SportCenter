namespace SportsCenterManagement.Application.Contracts.Workout;

public sealed class WorkoutResultResult
{
    private WorkoutResultResult(WorkoutResultResponse? result, string? errorCode, string? detail)
    {
        Result = result;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Result is not null;
    public WorkoutResultResponse? Result { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static WorkoutResultResult Success(WorkoutResultResponse result) => new(result, null, null);
    public static WorkoutResultResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}