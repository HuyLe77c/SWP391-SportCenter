using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SportsCenterManagement.Infrastructure.Ai;

/// <summary>
/// Calls the Groq chat-completions endpoint. Groq speaks the OpenAI wire format, so the request
/// stays small and no extra SDK is needed. The caller handles timeouts and upstream errors.
/// </summary>
public sealed partial class GroqChatClient(
    HttpClient httpClient,
    IOptions<AiOptions> options,
    ILogger<GroqChatClient> logger) : IAiChatClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly AiOptions _options = options.Value;

    public async Task<AiChatCompletion> CompleteAsync(
        AiChatPrompt prompt,
        CancellationToken cancellationToken = default)
    {
        var endpoint = $"{_options.BaseUrl.TrimEnd('/')}/chat/completions";

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        request.Content = JsonContent.Create(
            new
            {
                model = _options.Model,
                messages = new[]
                {
                    new { role = "system", content = prompt.SystemPrompt },
                    new { role = "user", content = prompt.UserPrompt },
                },
                temperature = _options.Temperature,
                max_completion_tokens = _options.MaxOutputTokens,
                reasoning_effort = string.IsNullOrWhiteSpace(_options.ReasoningEffort)
                    ? null
                    : _options.ReasoningEffort,
            },
            options: JsonOptions);

        var started = Stopwatch.GetTimestamp();
        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var elapsedMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        if (!response.IsSuccessStatusCode)
        {
            LogRejected(logger, (int)response.StatusCode, elapsedMs);
            throw new HttpRequestException(
                $"The AI provider rejected the request with status {(int)response.StatusCode}.");
        }

        string? content;
        string? finishReason = null;
        int promptTokens = 0;
        int completionTokens = 0;
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var choice = root.GetProperty("choices")[0];
            content = choice.GetProperty("message").GetProperty("content").GetString();
            if (choice.TryGetProperty("finish_reason", out var reason) && reason.ValueKind == JsonValueKind.String)
            {
                finishReason = reason.GetString();
            }

            if (root.TryGetProperty("usage", out var usage))
            {
                if (usage.TryGetProperty("prompt_tokens", out var promptValue) && promptValue.TryGetInt32(out var promptCount))
                {
                    promptTokens = promptCount;
                }

                if (usage.TryGetProperty("completion_tokens", out var completionValue) && completionValue.TryGetInt32(out var completionCount))
                {
                    completionTokens = completionCount;
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            LogInvalidResponse(logger, elapsedMs);
            throw new HttpRequestException("The AI provider returned an unexpected response.", exception);
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            LogInvalidResponse(logger, elapsedMs);
            throw new HttpRequestException("The AI provider returned an empty answer.");
        }

        LogCompleted(logger, elapsedMs, (int)response.StatusCode, promptTokens, completionTokens);
        return new AiChatCompletion(content.Trim(), promptTokens, completionTokens, finishReason);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Groq completion finished in {ElapsedMs} ms with status {StatusCode}; prompt {PromptTokens} tokens, completion {CompletionTokens} tokens.")]
    private static partial void LogCompleted(
        ILogger logger,
        long elapsedMs,
        int statusCode,
        int promptTokens,
        int completionTokens);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Groq rejected the request with status {StatusCode} after {ElapsedMs} ms.")]
    private static partial void LogRejected(ILogger logger, int statusCode, long elapsedMs);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Groq returned an unreadable response after {ElapsedMs} ms.")]
    private static partial void LogInvalidResponse(ILogger logger, long elapsedMs);
}
