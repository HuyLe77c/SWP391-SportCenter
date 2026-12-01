namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class NoShowPTSessionRequest
{
    /// <summary>Why the member did not attend; stored on the attendance row as its note.</summary>
    public string? Reason { get; init; }
}
