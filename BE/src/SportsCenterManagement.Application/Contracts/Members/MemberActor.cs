namespace SportsCenterManagement.Application.Contracts.Members;

public sealed record MemberActor(string? UserId, bool IsManager, bool IsStaff);
