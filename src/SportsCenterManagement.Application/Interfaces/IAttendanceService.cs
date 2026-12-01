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

    Task<AttendanceResult> UpdateAsync(
        Guid attendanceId,
        UpdateAttendanceRequest request,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<AttendanceSessionResult> LockAsync(
        Guid sessionId,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<AttendanceSessionResult> UnlockAsync(
        Guid sessionId,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<AttendanceResult> LockPtAsync(
        Guid ptSessionId,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<AttendanceResult> UnlockPtAsync(
        Guid ptSessionId,
        string? reason,
        AttendanceActor actor,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
