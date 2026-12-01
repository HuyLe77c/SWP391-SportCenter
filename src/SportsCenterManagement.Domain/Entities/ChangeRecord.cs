namespace SportsCenterManagement.Domain.Entities;

public sealed class ChangeRecord
{
    public Guid ChangeId { get; set; }
    public string? UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string RecordType { get; set; } = string.Empty;
    public Guid? RecordId { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public string? Reason { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; }
}
