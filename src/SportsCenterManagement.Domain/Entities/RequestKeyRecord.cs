namespace SportsCenterManagement.Domain.Entities;

public sealed class RequestKeyRecord
{
    public Guid RequestId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string ApiPath { get; set; } = string.Empty;
    public string RequestKey { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public string Status { get; set; } = "Processing";
    public int? ResultCode { get; set; }
    public string? ResultJson { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public byte[] Version { get; set; } = [];
}
