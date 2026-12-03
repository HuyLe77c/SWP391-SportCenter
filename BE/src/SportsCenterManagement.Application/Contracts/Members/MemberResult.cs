namespace SportsCenterManagement.Application.Contracts.Members;

public sealed class MemberResult
{
    private MemberResult(MemberResponse? member, string? errorCode, string? detail)
    {
        Member = member;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Member is not null;
    public MemberResponse? Member { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static MemberResult Success(MemberResponse member) => new(member, null, null);

    public static MemberResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
