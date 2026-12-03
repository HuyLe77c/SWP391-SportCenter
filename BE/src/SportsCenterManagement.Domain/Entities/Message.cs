namespace SportsCenterManagement.Domain.Entities;

public sealed class Message
{
    public Guid MessageId { get; set; }
    public string MessageType { get; set; } = string.Empty;
    public Guid? ParentMessageId { get; set; }
    public Guid? MemberId { get; set; }
    public string? SenderUserId { get; set; }
    public string? RecipientUserId { get; set; }
    public string? AssignedToUserId { get; set; }
    public string? Code { get; set; }
    public string? Category { get; set; }
    public string? Subject { get; set; }
    public string Body { get; set; } = string.Empty;
    public string? Status { get; set; }
    public string? RelatedType { get; set; }
    public Guid? RelatedId { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public byte[] Version { get; set; } = [];
}
