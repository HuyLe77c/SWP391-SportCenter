using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Accounts;

public sealed class ReplaceRolesRequest
{
    [Required]
    [MinLength(1)]
    public IReadOnlyCollection<string> Roles { get; init; } = [];
}
