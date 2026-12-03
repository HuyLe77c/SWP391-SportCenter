namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class MembershipResult
{
    private MembershipResult(MembershipResponse? membership, string? errorCode, string? detail)
    {
        Membership = membership;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Membership is not null;
    public MembershipResponse? Membership { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static MembershipResult Success(MembershipResponse membership) => new(membership, null, null);

    public static MembershipResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
