using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.Contracts.Rooms;

public sealed class CreateRoomRequest
{
    [StringLength(30, MinimumLength = 2)]
    public string? Code { get; init; }

    [Required]
    [StringLength(150, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Capacity { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }
}

