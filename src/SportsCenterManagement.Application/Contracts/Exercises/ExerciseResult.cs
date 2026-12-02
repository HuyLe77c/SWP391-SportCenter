namespace SportsCenterManagement.Application.Contracts.Exercises;

public sealed class ExerciseResult
{
    private ExerciseResult(ExerciseResponse? exercise, string? errorCode, string? detail)
    {
        Exercise = exercise;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Exercise is not null;
    public ExerciseResponse? Exercise { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static ExerciseResult Success(ExerciseResponse exercise) => new(exercise, null, null);
    public static ExerciseResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
