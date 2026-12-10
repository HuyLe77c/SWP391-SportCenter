namespace SportsCenterManagement.Infrastructure.Ai;

/// <summary>
/// Settings for the Groq chat-completions API. The key stays on the server and is read from
/// configuration or the environment, never from the browser.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public bool Enabled { get; init; } = true;

    /// <summary>Groq API key. Read from "Ai:ApiKey" or the Ai__ApiKey environment variable.</summary>
    public string ApiKey { get; init; } = string.Empty;

    public string BaseUrl { get; init; } = "https://api.groq.com/openai/v1";

    public string Model { get; init; } = "qwen/qwen3.8-27b";

    public int TimeoutSeconds { get; init; } = 20;

    /// <summary>
    /// Must fit the whole workout JSON (title, goal, summary, markdown and up to 8 exercises).
    /// A smaller cap cuts the JSON in the middle and the answer becomes unusable.
    /// </summary>
    public int MaxOutputTokens { get; init; } = 1600;

    public double Temperature { get; init; } = 0.3;

    /// <summary>
    /// Keeps Qwen in its fast instruction mode. "none" is valid for qwen3.8-27b;
    /// set it to an empty string when the configured model does not accept the value.
    /// </summary>
    public string ReasoningEffort { get; init; } = "none";

    /// <summary>Per-user request cap inside one minute. Zero turns the cap off.</summary>
    public int RequestsPerMinute { get; init; } = 8;

    public int MaxQuestionLength { get; init; } = 1000;

    public bool IsConfigured =>
        Enabled
        && !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(BaseUrl)
        && !string.IsNullOrWhiteSpace(Model);
}
