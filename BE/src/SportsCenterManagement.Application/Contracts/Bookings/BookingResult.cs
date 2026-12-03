namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed class BookingResult
{
    private BookingResult(BookingResponse? booking, string? errorCode, string? detail)
    {
        Booking = booking;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Booking is not null;
    public BookingResponse? Booking { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static BookingResult Success(BookingResponse booking) => new(booking, null, null);

    public static BookingResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
