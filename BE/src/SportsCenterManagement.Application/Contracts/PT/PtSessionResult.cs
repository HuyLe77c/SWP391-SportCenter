namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class PtSessionResult
{
    private PtSessionResult(PtSessionResponse? session, string? errorCode, string? detail)
    {
        Session = session;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Session is not null;
    public PtSessionResponse? Session { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static PtSessionResult Success(PtSessionResponse session) => new(session, null, null);

    public static PtSessionResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
