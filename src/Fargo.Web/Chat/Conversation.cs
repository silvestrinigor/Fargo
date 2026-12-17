namespace Fargo.Web.Chat;

/// <summary>
/// One stored chat turn. Only the role and text are kept, plus the names of any tools the assistant used (for the
/// UI). The model's intermediate tool-call and tool-result content is deliberately not stored: it is rebuilt as
/// plain text for context, which keeps the saved form small and safe to resend to any provider.
/// </summary>
public sealed record StoredMessage(string Role, string Text, IReadOnlyList<string> Tools, DateTimeOffset At)
{
    public const string UserRole = "user";
    public const string AssistantRole = "assistant";
}

/// <summary>A saved conversation with its messages, owned by one user.</summary>
public sealed record Conversation(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    List<StoredMessage> Messages);

/// <summary>A conversation's entry in the per-user index that drives the history list, without its messages.</summary>
public sealed record ConversationSummary(
    Guid Id,
    string Title,
    DateTimeOffset UpdatedAt,
    int MessageCount);
