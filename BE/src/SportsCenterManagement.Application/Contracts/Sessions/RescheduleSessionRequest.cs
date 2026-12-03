using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Sessions;

public sealed class RescheduleSessionRequest
{
    [Required]
    public DateTimeOffset StartAt { get; init; }

    public DateTimeOffset? EndAt { get; init; }

    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string Reason { get; init; } = string.Empty;
}
