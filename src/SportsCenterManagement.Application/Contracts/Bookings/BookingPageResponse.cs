namespace SportsCenterManagement.Application.Contracts.Bookings;

public sealed class BookingPageResponse
{
    public IReadOnlyCollection<BookingResponse> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}
