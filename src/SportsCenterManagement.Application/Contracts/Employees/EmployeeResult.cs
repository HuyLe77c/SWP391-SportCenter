namespace SportsCenterManagement.Application.Contracts.Employees;

public sealed class EmployeeResult
{
    private EmployeeResult(EmployeeResponse? employee, string? errorCode, string? detail)
    {
        Employee = employee;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Employee is not null;
    public EmployeeResponse? Employee { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static EmployeeResult Success(EmployeeResponse employee) => new(employee, null, null);

    public static EmployeeResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
