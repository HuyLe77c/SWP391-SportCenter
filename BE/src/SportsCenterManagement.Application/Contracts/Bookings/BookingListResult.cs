namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed class BookingListResult
{
    private BookingListResult(BookingPageResponse? page, string? errorCode, string? detail)
    {
        Page = page;
        ErrorCode = errorCode;
        Detail = detail;
    }

    public bool Succeeded => Page is not null;
    public BookingPageResponse? Page { get; }
    public string? ErrorCode { get; }
    public string? Detail { get; }

    public static BookingListResult Success(BookingPageResponse page) => new(page, null, null);

    public static BookingListResult Failure(string errorCode, string detail) => new(null, errorCode, detail);
}
