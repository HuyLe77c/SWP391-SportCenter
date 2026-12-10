namespace SportsCenterManagement.Application.Contracts.Ai;

public sealed class AiResult<T> where T : class
{
    public AiResult(T? value, string? errorCode, string? detail)
    {
        Value = value;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Value is not null;
    public T? Value { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }
}

public static class AiResults
{
    public static AiResult<T> Success<T>(T value) where T : class => new(value, null, null);

    public static AiResult<T> Failure<T>(string errorCode, string detail) where T : class
        => new(null, errorCode, detail);
}
