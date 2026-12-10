namespace SportsCenterManagement.Infrastructure.Ai;

public sealed record AiChatPrompt(string SystemPrompt, string UserPrompt);

public sealed record AiChatCompletion(string Content, int PromptTokens, int CompletionTokens);

public interface IAiChatClient
{
    Task<AiChatCompletion> CompleteAsync(
        AiChatPrompt prompt,
        CancellationToken cancellationToken = default);
}
