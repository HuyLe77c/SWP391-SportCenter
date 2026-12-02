namespace SportsCenterManagement.Application.Contracts.Support;

public sealed class SupportRequestResult<T>
{
    public SupportRequestResult(T? value, string? errorCode, string? detail)
    {
        Value = value;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => ErrorCode is null;
    public T? Value { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }
}

public static class SupportRequestResults
{
    public static SupportRequestResult<T> Success<T>(T value) => new(value, null, null);

    public static SupportRequestResult<T> Failure<T>(string errorCode, string detail)
        => new(default, errorCode, detail);
}
