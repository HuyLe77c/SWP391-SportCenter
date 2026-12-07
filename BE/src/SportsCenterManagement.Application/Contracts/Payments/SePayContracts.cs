using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SportsCenterManagement.Application.Contracts.Payments;

public sealed class SePayWebhookRequest
{
    [JsonRequired] public long Id { get; init; }
    [JsonRequired] public string Gateway { get; init; } = "";
    [JsonRequired] public string TransactionDate { get; init; } = "";
    [JsonRequired] public string AccountNumber { get; init; } = "";
    public string? SubAccount { get; init; }
    public string? Code { get; init; }
    public string? Content { get; init; }
    [JsonRequired] public string TransferType { get; init; } = "";
    [JsonRequired] public decimal TransferAmount { get; init; }
    public string? ReferenceCode { get; init; }
}

public sealed record SePayWebhookResult(bool Accepted, string? Disposition = null);

public sealed class SePayEventQuery
{
    [Range(1, int.MaxValue)] public int Page { get; init; } = 1;
    [Range(1, 100)] public int PageSize { get; init; } = 20;
    [StringLength(40)] public string? Disposition { get; init; }
    public Guid? PaymentId { get; init; }
}

public sealed record SePayEventResponse(long TransactionId, bool IsTest, string Gateway, string AccountNumber,
    decimal Amount, string Direction, string? TransferReference, string? ReferenceCode, Guid? PaymentId,
    DateTime TransactionAt, DateTime ReceivedAt, string Disposition, string Reason, int PayloadConflictCount);

public sealed record SePayEventPageResponse(IReadOnlyList<SePayEventResponse> Items, int Page, int PageSize, int TotalCount);
