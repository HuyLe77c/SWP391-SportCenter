namespace SportsCenterManagement.Application.Contracts.Attendance;

public sealed record AttendanceActor(string? UserId, bool IsStaff, bool IsCenterManager);
