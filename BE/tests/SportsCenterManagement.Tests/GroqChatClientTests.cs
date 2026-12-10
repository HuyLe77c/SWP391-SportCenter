using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SportsCenterManagement.Infrastructure.Ai;

namespace SportsCenterManagement.Tests;

public sealed class GroqChatClientTests
{
    private static readonly AiOptions TestOptions = new()
    {
        ApiKey = "secret-key",
        BaseUrl = "https://api.groq.test/openai/v1",
        Model = "qwen/qwen3.8-27b",
        MaxOutputTokens = 321,
        Temperature = 0.2,
    };

    [Fact]
    public async Task SendsAnOpenAiCompatibleRequestAndReadsTheAnswer()
    {
        string? body = null;
        using var handler = new StubHandler(async request =>
        {
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return Json(HttpStatusCode.OK, """
                {
                  "choices": [ { "message": { "content": "Xin chào từ Groq" } } ],
                  "usage": { "prompt_tokens": 120, "completion_tokens": 30 }
                }
                """);
        });
        using var httpClient = new HttpClient(handler);
        var client = new GroqChatClient(
            httpClient,
            Options.Create(TestOptions),
            NullLogger<GroqChatClient>.Instance);

        var completion = await client.CompleteAsync(new AiChatPrompt("system text", "user text"));

        Assert.Equal("Xin chào từ Groq", completion.Content);
        Assert.Equal(120, completion.PromptTokens);
        Assert.Equal(30, completion.CompletionTokens);

        var request = handler.LastRequest;
        Assert.NotNull(request);
        Assert.Equal("https://api.groq.test/openai/v1/chat/completions", request.RequestUri!.ToString());
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal("secret-key", request.Headers.Authorization.Parameter);

        using var document = JsonDocument.Parse(body!);
        var root = document.RootElement;
        Assert.Equal("qwen/qwen3.8-27b", root.GetProperty("model").GetString());
        Assert.Equal(321, root.GetProperty("max_completion_tokens").GetInt32());
        Assert.Equal("none", root.GetProperty("reasoning_effort").GetString());
        var messages = root.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("system text", messages[0].GetProperty("content").GetString());
        Assert.Equal("user", messages[1].GetProperty("role").GetString());
        Assert.Equal("user text", messages[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task ReadsTheStopReasonSoATruncatedAnswerIsVisible()
    {
        using var handler = new StubHandler(_ => Task.FromResult(Json(HttpStatusCode.OK, """
            {
              "choices": [ { "message": { "content": "{\"title\":\"cut" }, "finish_reason": "length" } ]
            }
            """)));
        using var httpClient = new HttpClient(handler);
        var client = new GroqChatClient(
            httpClient,
            Options.Create(TestOptions),
            NullLogger<GroqChatClient>.Instance);

        var completion = await client.CompleteAsync(new AiChatPrompt("system", "user"));

        Assert.Equal("length", completion.FinishReason);
    }

    [Fact]
    public async Task RejectedRequestThrows()
    {
        using var handler = new StubHandler(_ => Task.FromResult(Json(HttpStatusCode.TooManyRequests, "{\"error\":\"rate\"}")));
        using var httpClient = new HttpClient(handler);
        var client = new GroqChatClient(
            httpClient,
            Options.Create(TestOptions),
            NullLogger<GroqChatClient>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.CompleteAsync(new AiChatPrompt("system", "user")));
    }

    [Fact]
    public async Task EmptyAnswerThrows()
    {
        using var handler = new StubHandler(_ => Task.FromResult(Json(
            HttpStatusCode.OK,
            "{\"choices\":[{\"message\":{\"content\":\"\"}}]}")));
        using var httpClient = new HttpClient(handler);
        var client = new GroqChatClient(
            httpClient,
            Options.Create(TestOptions),
            NullLogger<GroqChatClient>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.CompleteAsync(new AiChatPrompt("system", "user")));
    }

    [Fact]
    public async Task UnreadableAnswerThrows()
    {
        using var handler = new StubHandler(_ => Task.FromResult(Json(HttpStatusCode.OK, "{\"unexpected\":true}")));
        using var httpClient = new HttpClient(handler);
        var client = new GroqChatClient(
            httpClient,
            Options.Create(TestOptions),
            NullLogger<GroqChatClient>.Instance);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.CompleteAsync(new AiChatPrompt("system", "user")));
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            return responder(request);
        }
    }
}
