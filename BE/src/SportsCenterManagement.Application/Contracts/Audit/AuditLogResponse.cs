namespace SportsCenterManagement.Application.Contracts.Audit;

/// <summary>
/// One <c>ChangeHistory</c> row. The values are returned exactly as they were recorded; the API
/// never edits or rewrites an audit row, which is why there is no update endpoint.
/// </summary>
public sealed class AuditLogResponse
{
    public Guid ChangeId { get; init; }
    public string Action { get; init; } = string.Empty;
    public string RecordType { get; init; } = string.Empty;
    public Guid? RecordId { get; init; }

    /// <summary>Id of the account that made the change; null for system work such as a job.</summary>
    public string? ActorUserId { get; init; }

    /// <summary>Email of the actor when the account still exists.</summary>
    public string? ActorEmail { get; init; }

    public string? Reason { get; init; }
    public string? IpAddress { get; init; }

    /// <summary>JSON of the state before the change, when the action recorded one.</summary>
    public string? BeforeJson { get; init; }

    /// <summary>JSON of the state after the change, when the action recorded one.</summary>
    public string? AfterJson { get; init; }

    public DateTime CreatedAt { get; init; }
}
