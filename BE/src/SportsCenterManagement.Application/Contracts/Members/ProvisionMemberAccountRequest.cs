using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Members;

public sealed class ProvisionMemberAccountRequest
{
    [StringLength(256, MinimumLength = 8)]
    public string? Password { get; init; }
}
