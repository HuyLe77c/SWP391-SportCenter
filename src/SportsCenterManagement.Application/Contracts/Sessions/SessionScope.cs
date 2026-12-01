namespace SportsCenterManagement.Application.Contracts.Sessions;

/// <summary>
/// How much of the schedule the caller may read: staff see everything, a coach sees
/// their own assignments, and a member sees the published sessions only.
/// </summary>
public enum SessionScope
{
    Staff,
    Coach,
    Member,
}
