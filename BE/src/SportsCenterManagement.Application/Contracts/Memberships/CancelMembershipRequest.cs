using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Memberships;

public sealed class CancelMembershipRequest
{
    [Required]
    [StringLength(500, MinimumLength = 3)]
    public string Reason { get; init; } = string.Empty;
}
