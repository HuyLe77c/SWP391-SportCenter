using System.Net.Http.Json;

namespace SportsCenterManagement.Tests;

internal static class CashMembershipTestRequests
{
    // Existing scenarios explicitly supply the amount; each helper call is a distinct cash operation.
    public static async Task<HttpResponseMessage> PostCashMembershipAsync<T>(this HttpClient client, string path, T payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(payload) };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        return await client.SendAsync(request);
    }
}
