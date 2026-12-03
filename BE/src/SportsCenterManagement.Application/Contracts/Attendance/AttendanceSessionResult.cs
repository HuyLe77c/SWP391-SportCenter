namespace SportsCenterManagement.Application.Contracts.Attendance;

public sealed class AttendanceSessionResult
{
    private AttendanceSessionResult(
        SessionAttendanceResponse? session,
        string? errorCode,
        string? detail)
    {
        Session = session;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Session is not null;
    public SessionAttendanceResponse? Session { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static AttendanceSessionResult Success(SessionAttendanceResponse session)
        => new(session, null, null);

    public static AttendanceSessionResult Failure(string errorCode, string detail)
        => new(null, errorCode, detail);
}
