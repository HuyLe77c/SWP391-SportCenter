namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class CompletePTSessionRequest
{
    /// <summary>Present (default) or Late. A missed session belongs to the no-show endpoint.</summary>
    public string? Status { get; init; }

    public DateTimeOffset? CheckInAt { get; init; }
    public DateTimeOffset? CheckOutAt { get; init; }

    /// <summary>Post-session note.</summary>
    public string? Notes { get; init; }
}
