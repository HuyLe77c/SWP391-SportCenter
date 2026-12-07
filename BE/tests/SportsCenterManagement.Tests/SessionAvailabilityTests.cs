using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Contracts.Bookings;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed class SessionAvailabilityTests
{
    [Theory]
    [InlineData("Open", "Published", 2, 0, false, true)]
    [InlineData("Open", "Published", 2, 1, false, true)]
    [InlineData("Open", "Published", 2, 2, false, false)]
    [InlineData("Open", "Published", 2, 3, false, false)]
    [InlineData("Open", "Draft", 2, 0, false, false)]
    [InlineData("Open", "Paused", 2, 0, false, false)]
    [InlineData("Open", "Archived", 2, 0, false, false)]
    [InlineData("Full", "Published", 2, 0, false, false)]
    [InlineData("Scheduled", "Published", 2, 0, false, false)]
    [InlineData("Cancelled", "Published", 2, 0, false, false)]
    [InlineData("Completed", "Published", 2, 0, false, false)]
    [InlineData("InProgress", "Published", 2, 0, false, false)]
    [InlineData("Open", "Published", 2, 0, true, false)]
    public async Task IsBookableReflectsSessionClassTimeAndRemainingCapacity(
        string sessionStatus, string classStatus, int capacity, int confirmedCount, bool started, bool expected)
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "availability@example.test", "Member");
        var sessionId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
            var sportClass = new SportClass { ClassId = Guid.NewGuid(), ClassName = "Availability class", Status = classStatus };
            db.Classes.Add(sportClass);
            db.ClassSessions.Add(new ClassSession
            {
                SessionId = sessionId, ClassId = sportClass.ClassId, Status = sessionStatus, Capacity = capacity,
                StartAt = started ? DateTime.UtcNow.AddMinutes(-10) : DateTime.UtcNow.AddHours(1),
                EndAt = DateTime.UtcNow.AddHours(2),
            });
            for (var i = 0; i < confirmedCount; i++)
                db.Bookings.Add(new Booking { BookingId = Guid.NewGuid(), SessionId = sessionId, MemberId = Guid.NewGuid(), Status = "Confirmed" });
            // Cancelled reservations must never reduce remaining capacity.
            db.Bookings.Add(new Booking { BookingId = Guid.NewGuid(), SessionId = sessionId, MemberId = Guid.NewGuid(), Status = "Cancelled" });
            await db.SaveChangesAsync();
        }
        using var client = await TestApiFactory.ClientForAsync(factory, "availability@example.test", TestApiFactory.Password);
        var response = await client.GetAsync($"/api/v1/class-sessions/{sessionId}/availability");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<SessionAvailabilityResponse>())!;
        Assert.Equal(expected, body.IsBookable);
        Assert.Equal(Math.Max(0, capacity - confirmedCount), body.RemainingSeats);
        Assert.Equal(confirmedCount, body.ConfirmedCount);
        Assert.Equal(capacity, body.Capacity);
        Assert.Equal(sessionStatus, body.Status);
    }

    [Fact]
    public async Task UnknownSessionKeepsNotFoundResponse()
    {
        using var factory = TestApiFactory.Create();
        await TestApiFactory.CreateUserAsync(factory, "availability@example.test", "Member");
        using var client = await TestApiFactory.ClientForAsync(factory, "availability@example.test", TestApiFactory.Password);
        var response = await client.GetAsync($"/api/v1/class-sessions/{Guid.NewGuid()}/availability");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(BookingErrorCodes.SessionNotFound, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
