namespace SportsCenterManagement.Domain.Entities;

public sealed class Setting
{
    public string Name { get; set; } = string.Empty;
    public string ValueJson { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] Version { get; set; } = [];
}
