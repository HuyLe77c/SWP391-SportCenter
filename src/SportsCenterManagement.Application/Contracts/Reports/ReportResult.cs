namespace SportsCenterManagement.Application.Contracts.Reports;

public sealed class ReportResult<T>
{
    public ReportResult(T? value, string? errorCode, string? detail)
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

public static class ReportResults
{
    public static ReportResult<T> Success<T>(T value) => new(value, null, null);

    public static ReportResult<T> Failure<T>(string errorCode, string detail)
        => new(default, errorCode, detail);
}
