namespace SportsCenterManagement.Application.Contracts.Common;

public sealed class OperationResult
{
    private OperationResult(string? errorCode, string? detail)
    {
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => ErrorCode is null;
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static OperationResult Success() => new(null, null);

    public static OperationResult Failure(string errorCode, string detail) => new(errorCode, detail);
}
