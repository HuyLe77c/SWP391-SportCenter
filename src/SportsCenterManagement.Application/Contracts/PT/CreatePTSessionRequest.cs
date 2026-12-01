using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class CreatePTSessionRequest
{
    [Required]
    public Guid CoachId { get; init; }

    [Required]
    public DateTimeOffset StartAt { get; init; }

    [Range(15, 240)]
    public int? DurationMinutes { get; init; }

    [StringLength(150)]
    public string? Location { get; init; }

    [StringLength(1000)]
    public string? Notes { get; init; }

    /// <summary>
    /// Optional: when omitted the member's current active membership is used.
    /// </summary>
    public Guid? MembershipId { get; init; }
}
