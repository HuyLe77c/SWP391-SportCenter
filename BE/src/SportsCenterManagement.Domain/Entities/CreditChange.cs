namespace SportsCenterManagement.Domain.Entities;

public sealed class CreditChange
{
    public Guid CreditChangeId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid MemberId { get; set; }
    public string CreditType { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public Guid SourceId { get; set; }
    public string ChangeType { get; set; } = string.Empty;
    public int Credits { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
}
