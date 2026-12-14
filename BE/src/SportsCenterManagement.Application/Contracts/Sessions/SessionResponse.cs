namespace SportsCenterManagement.Application.Contracts.Sessions;

public sealed class SessionResponse
{
    public Guid SessionId { get; init; }
    public Guid ClassId { get; init; }
    public string ClassNumber { get; init; } = string.Empty;
    public required string RegistrationType { get; init; }
    public string ClassName { get; init; } = string.Empty;
    public Guid SportId { get; init; }
    public string SportName { get; init; } = string.Empty;
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public int Capacity { get; init; }
    public int BookedCount { get; init; }
    public string? Location { get; init; }
    public Guid? RoomId { get; init; }
    public string? RoomCode { get; init; }
    public string? RoomName { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? Notes { get; init; }
    public DateTime? AttendanceLockedAt { get; init; }
    public IReadOnlyCollection<SessionCoachResponse> Coaches { get; init; } = [];
    public DateTime CreatedAt { get; init; }
}
