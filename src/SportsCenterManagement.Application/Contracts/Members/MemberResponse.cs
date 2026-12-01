namespace SportsCenterManagement.Application.Contracts.Members;

public sealed class MemberResponse
{
    public required Guid MemberId { get; init; }
    public required string MemberNumber { get; init; }
    public string? UserId { get; init; }
    public required string FullName { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? Gender { get; init; }
    public string? Email { get; init; }
    public required string PhoneNumber { get; init; }
    public string? Address { get; init; }
    public string? EmergencyContactName { get; init; }
    public string? EmergencyContactPhone { get; init; }
    public required string Status { get; init; }
    public string? Notes { get; init; }
    public required DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}
