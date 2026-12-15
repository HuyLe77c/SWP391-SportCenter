namespace SportsCenterManagement.Domain.Entities;

public sealed class Plan
{
    public Guid PlanId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int Priority { get; set; } = 1;

    public int DurationValue { get; set; }
    public string DurationUnit { get; set; } = string.Empty;
    public string BenefitsJson { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] Version { get; set; } = [];
}
