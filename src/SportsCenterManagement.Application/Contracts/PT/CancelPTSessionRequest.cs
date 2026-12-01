using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class CancelPTSessionRequest
{
    [StringLength(500)]
    public string? Reason { get; init; }
}
