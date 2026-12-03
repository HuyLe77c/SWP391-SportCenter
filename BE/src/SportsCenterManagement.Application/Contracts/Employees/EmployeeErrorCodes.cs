namespace SportsCenterManagement.Application.Contracts.Employees;

public static class EmployeeErrorCodes
{
    public const string NotFound = "EMPLOYEE_NOT_FOUND";
    public const string AlreadyExists = "EMPLOYEE_ALREADY_EXISTS";
    public const string Forbidden = "AUTH_FORBIDDEN";
    public const string ValidationError = "VALIDATION_ERROR";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
}
