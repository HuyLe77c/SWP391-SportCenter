using SportsCenterManagement.Application.Contracts.Payments;

namespace SportsCenterManagement.Application.Interfaces;

public interface ISePayPaymentService
{
    Task<SePayWebhookResult> ProcessAsync(SePayWebhookRequest request, string payloadDigest, CancellationToken cancellationToken);
    Task<SePayEventPageResponse> ListEventsAsync(SePayEventQuery query, CancellationToken cancellationToken);
}
