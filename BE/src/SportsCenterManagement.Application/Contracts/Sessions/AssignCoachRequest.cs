using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Sessions;

public sealed class AssignCoachRequest
{
    [Required]
    public Guid CoachId { get; init; }

    [StringLength(500)]
    public string? Reason { get; init; }
}
