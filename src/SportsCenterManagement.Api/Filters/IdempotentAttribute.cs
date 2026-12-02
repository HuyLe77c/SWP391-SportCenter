namespace SportsCenterManagement.Api.Filters;

/// <summary>
/// Section 20.8: marks an endpoint whose side effects must not happen twice when the client
/// retries with the same Idempotency-Key.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class IdempotentAttribute : Attribute;
