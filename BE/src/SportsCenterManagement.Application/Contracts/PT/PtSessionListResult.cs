namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class PtSessionListResult
{
    private PtSessionListResult(PtSessionPageResponse? page, string? errorCode, string? detail)
    {
        Page = page;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Page is not null;
    public PtSessionPageResponse? Page { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static PtSessionListResult Success(PtSessionPageResponse page) => new(page, null, null);

    public static PtSessionListResult Failure(string errorCode, string detail)
        => new(null, errorCode, detail);
}
