namespace SportsCenterManagement.Application.Contracts.Common;

/// <summary>Section 20.8: answers for a reused Idempotency-Key.</summary>
public static class IdempotencyErrorCodes
{
    public const string KeyReused = "IDEMPOTENCY_KEY_REUSED";
    public const string InProgress = "IDEMPOTENCY_IN_PROGRESS";
}
