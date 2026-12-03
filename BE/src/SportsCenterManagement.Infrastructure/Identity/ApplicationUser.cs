using Microsoft.AspNetCore.Identity;

namespace SportsCenterManagement.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser
{
    public string AccountStatus { get; set; } = "Active";
    public DateTime CreatedAt { get; set; }
    public byte[] Version { get; set; } = [];
}
