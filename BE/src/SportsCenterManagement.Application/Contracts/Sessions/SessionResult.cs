namespace SportsCenterManagement.Application.Contracts.Sessions;

public sealed class SessionResult
{
    private SessionResult(SessionResponse? session, string? errorCode, string? detail)
    {
        Session = session;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Session is not null;
    public SessionResponse? Session { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static SessionResult Success(SessionResponse session) => new(session, null, null);

    public static SessionResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
