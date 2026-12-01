namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class TerminateEmployeeResult
{
    private TerminateEmployeeResult(TerminateEmployeeResponse? response, string? errorCode, string? detail)
    {
        Response = response;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Response is not null;
    public TerminateEmployeeResponse? Response { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static TerminateEmployeeResult Success(TerminateEmployeeResponse response) => new(response, null, null);

    public static TerminateEmployeeResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
