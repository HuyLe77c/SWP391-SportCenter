using SportsCenterManagement.Application.Contracts.Bookings;

namespace SportsCenterManagement.Application.Interfaces;

public interface IBookingService
{
    Task<CourseBookingResult> BookCourseAsync(
        Guid classId, BookingActor actor, string? ipAddress, CancellationToken cancellationToken,
        Guid? targetMemberId = null);

    Task<BookingResult> CreateAsync(
        CreateBookingRequest request,
        BookingActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<BookingListResult> ListMineAsync(
        BookingQuery query,
        BookingActor actor,
        CancellationToken cancellationToken = default);

    Task<BookingResult> GetAsync(
        Guid bookingId,
        BookingActor actor,
        CancellationToken cancellationToken = default);

    Task<BookingResult> CancelAsync(
        Guid bookingId,
        CancelBookingRequest request,
        BookingActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<BookingListResult> ListForSessionAsync(
        Guid sessionId,
        BookingQuery query,
        BookingActor actor,
        CancellationToken cancellationToken = default);

    Task<AvailabilityResult> GetAvailabilityAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);
}
