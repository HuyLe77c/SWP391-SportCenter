namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class PtAvailabilityResult
{
    private PtAvailabilityResult(PtAvailabilityResponse? availability, string? errorCode, string? detail)
    {
        Availability = availability;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Availability is not null;
    public PtAvailabilityResponse? Availability { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static PtAvailabilityResult Success(PtAvailabilityResponse availability)
        => new(availability, null, null);

    public static PtAvailabilityResult Failure(string errorCode, string detail)
        => new(null, errorCode, detail);
}
