using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Accounts;

public sealed class LockAccountRequest
{
    [StringLength(500)]
    public string? Reason { get; init; }
}
