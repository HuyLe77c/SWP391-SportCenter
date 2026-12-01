using SportsCenterManagement.Application.Contracts.Attendance;

namespace SportsCenterManagement.Application.Interfaces;

public interface IAttendanceService
{
    Task<AttendanceSessionResult> GetForSessionAsync(
        Guid sessionId,
        AttendanceActor actor,
        CancellationToken cancellationToken = default);

    Task<AttendanceSessionResult> RecordAsync(
        Guid sessionId,
        RecordAttendanceRequest request,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
