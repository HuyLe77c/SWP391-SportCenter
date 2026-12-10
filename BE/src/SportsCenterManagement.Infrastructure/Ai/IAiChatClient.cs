namespace SportsCenterManagement.Infrastructure.Ai;

public sealed record AiChatPrompt(string SystemPrompt, string UserPrompt);

/// <summary>
/// The provider answer plus its stop reason. "length" means the output cap cut the text,
/// so a JSON answer would be truncated and unusable.
/// </summary>
public sealed record AiChatCompletion(
    string Content,
    int PromptTokens,
    int CompletionTokens,
    string? FinishReason = null);

public interface IAiChatClient
{
    Task<AiChatCompletion> CompleteAsync(
        AiChatPrompt prompt,
        CancellationToken cancellationToken = default);
}
