namespace SportsCenterManagement.Domain.Entities;

public static class RegistrationTypes
{
    public const string SingleSession = "SingleSession";
    public const string FullCourse = "FullCourse";
    public const string Both = "Both";
}

public sealed class SportClass
{
    public Guid ClassId { get; set; }
    public string ClassNumber { get; set; } = string.Empty;
    public Guid SportId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Level { get; set; }
    public string RegistrationType { get; set; } = RegistrationTypes.Both;
    public int MaxMembers { get; set; }
    public int DurationMinutes { get; set; }
    public string Status { get; set; } = "Draft";
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public byte[] Version { get; set; } = [];
}
