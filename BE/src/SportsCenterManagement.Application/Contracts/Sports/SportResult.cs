namespace SportsCenterManagement.Application.Contracts.Sports;

public sealed class SportResult
{
    private SportResult(SportResponse? sport, string? errorCode, string? detail)
    {
        Sport = sport;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Sport is not null;
    public SportResponse? Sport { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static SportResult Success(SportResponse sport) => new(sport, null, null);

    public static SportResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
