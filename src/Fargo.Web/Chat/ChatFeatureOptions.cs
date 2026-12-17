namespace Fargo.Web.Chat;

/// <summary>
/// Settings of the AI chat assistant, bound from the <c>Chat</c> configuration section. The feature is off unless
/// <see cref="Enabled"/> is set, so the app runs unchanged when it is not configured.
/// </summary>
/// <remarks>
/// The model provider is chosen by configuration (<see cref="Provider"/>), never in code, so the model can be
/// decided or changed without a code change. Secrets such as <see cref="ApiKey"/> come from user-secrets or a vault,
/// never from <c>appsettings.json</c>.
/// </remarks>
public sealed class ChatFeatureOptions
{
    public const string SectionName = "Chat";

    public bool Enabled { get; set; }

    /// <summary>Which model service to use: <c>Preview</c>, <c>OpenAI</c>, <c>AzureOpenAI</c> or <c>OpenAICompatible</c>.</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>
    /// The local preview provider: a canned, offline assistant for seeing the UI without a model or the MCP server.
    /// </summary>
    public bool IsPreview => (Provider ?? string.Empty).Trim().ToLowerInvariant() is "preview" or "fake" or "demo";

    /// <summary>The model or deployment name the provider expects.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>The service endpoint, required by <c>AzureOpenAI</c> and <c>OpenAICompatible</c>.</summary>
    public string? Endpoint { get; set; }

    /// <summary>The API key. Omit it for <c>AzureOpenAI</c> with managed identity.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Upper bound on tool-call rounds per message, so a loop cannot run away.</summary>
    public int MaxToolIterations { get; set; } = 5;

    /// <summary>How many of the most recent messages are kept and resent as context.</summary>
    public int MaxHistoryMessages { get; set; } = 20;

    public int RequestTimeoutSeconds { get; set; } = 60;

    /// <summary>Rejects a single message longer than this many characters.</summary>
    public int MaxMessageLength { get; set; } = 4000;

    /// <summary>Per-user limit on messages in a rolling minute.</summary>
    public int MaxMessagesPerMinute { get; set; } = 15;

    /// <summary>Per-user limit on messages in a calendar day (UTC).</summary>
    public int MaxMessagesPerDay { get; set; } = 300;

    /// <summary>
    /// Whether write tools may be offered to the model. Off by default, so only read tools are exposed even if a
    /// write tool is allow-listed. Turning this on needs a per-action confirmation step (not yet built).
    /// </summary>
    public bool AllowWriteTools { get; set; }

    /// <summary>Overrides the built-in system prompt when set.</summary>
    public string? SystemPrompt { get; set; }

    public McpOptions Mcp { get; set; } = new();

    public sealed class McpOptions
    {
        /// <summary>
        /// The MCP tool names the assistant may call. Empty means none, so nothing is exposed by default; list the
        /// read-only tools to enable them.
        /// </summary>
        public List<string> AllowedTools { get; set; } = [];
    }
}
