namespace SportsCenterManagement.Application.Contracts.PT;

public sealed class PtAvailabilityResponse
{
    public Guid CoachId { get; init; }
    public string CoachName { get; init; } = string.Empty;
    public DateOnly Date { get; init; }
    public int UtcOffsetMinutes { get; init; }
    public int DurationMinutes { get; init; }
    public IReadOnlyCollection<PtSlotResponse> Slots { get; init; } = [];
}

public sealed class PtSlotResponse
{
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public bool IsAvailable { get; init; }
}
