namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class MembershipListResponse
{
    public IReadOnlyCollection<MembershipResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}

public sealed class MembershipListResult
{
    private MembershipListResult(MembershipListResponse? list, string? errorCode, string? detail)
    {
        List = list;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => List is not null;
    public MembershipListResponse? List { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static MembershipListResult Success(MembershipListResponse list) => new(list, null, null);

    public static MembershipListResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
