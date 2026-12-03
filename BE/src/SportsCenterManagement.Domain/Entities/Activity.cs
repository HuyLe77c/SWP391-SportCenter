namespace SportsCenterManagement.Domain.Entities;

public sealed class Activity
{
    public Guid ActivityId { get; set; }
    public string ActivityType { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Instructions { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
}
