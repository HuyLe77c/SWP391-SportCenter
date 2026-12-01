namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed class AvailabilityResult
{
    private AvailabilityResult(SessionAvailabilityResponse? availability, string? errorCode, string? detail)
    {
        Availability = availability;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Availability is not null;
    public SessionAvailabilityResponse? Availability { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static AvailabilityResult Success(SessionAvailabilityResponse availability)
        => new(availability, null, null);

    public static AvailabilityResult Failure(string errorCode, string detail)
        => new(null, errorCode, detail);
}
