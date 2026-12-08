using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Sessions;

public sealed class UpdateSessionRequest
{
    [Range(1, 1000)]
    public int? Capacity { get; init; }

    [StringLength(150)]
    public string? Location { get; init; }

    [StringLength(1000)]
    public string? Notes { get; init; }

    public Guid? RoomId { get; init; }
}
