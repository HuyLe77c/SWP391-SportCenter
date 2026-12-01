namespace SportsCenterManagement.Application.Contracts.Classes;

public sealed class ClassResult
{
    private ClassResult(ClassResponse? classResponse, string? errorCode, string? detail)
    {
        Class = classResponse;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Class is not null;
    public ClassResponse? Class { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static ClassResult Success(ClassResponse classResponse) => new(classResponse, null, null);

    public static ClassResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
