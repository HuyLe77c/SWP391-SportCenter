namespace SportsCenterManagement.Application.Contracts.PT;

/// <summary>
/// The signed-in caller. Member and coach identities are resolved from this account,
/// never accepted from the request body.
/// </summary>
public sealed record PtSessionActor(string? UserId, bool IsStaff);
