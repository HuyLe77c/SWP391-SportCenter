namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class PlanResult
{
    private PlanResult(PlanResponse? plan, string? errorCode, string? detail)
    {
        Plan = plan;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Plan is not null;
    public PlanResponse? Plan { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static PlanResult Success(PlanResponse plan) => new(plan, null, null);

    public static PlanResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
