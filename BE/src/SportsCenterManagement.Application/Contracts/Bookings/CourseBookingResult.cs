namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed record CourseBookingResponse(int CreatedCount, int AlreadyBookedCount);

public sealed record CourseBookingResult(CourseBookingResponse? Response, string? ErrorCode, string? Detail)
{
    public static CourseBookingResult Failure(string code, string detail) => new(null, code, detail);
}
