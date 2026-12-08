using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Rooms;

public sealed class UpdateRoomRequest
{
    [StringLength(150, MinimumLength = 1)]
    public string? Name { get; init; }

    [Range(1, int.MaxValue)]
    public int? Capacity { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }
}

