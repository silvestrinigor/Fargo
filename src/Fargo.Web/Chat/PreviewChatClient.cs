using Microsoft.Extensions.AI;
using System.Runtime.CompilerServices;

namespace Fargo.Web.Chat;

/// <summary>
/// A local stand-in <see cref="IChatClient"/> that streams a canned reply with no network call, so the chat UI and
/// its behaviour can be seen without a configured model. Selected with <c>Chat:Provider = Preview</c>.
/// </summary>
/// <remarks>
/// It never reaches a real model and never calls tools; it only echoes a short, obviously-fake response.
/// </remarks>
internal sealed class PreviewChatClient : IChatClient
{
    private static readonly TimeSpan WordDelay = TimeSpan.FromMilliseconds(40);

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var question = messages.LastOrDefault(m => m.Role == ChatRole.User)?.Text?.Trim();

        foreach (var word in BuildReply(question).Split(' '))
        {
            cancellationToken.ThrowIfCancellationRequested();

            yield return new ChatResponseUpdate(ChatRole.Assistant, word + ' ');

            await Task.Delay(WordDelay, cancellationToken);
        }
    }

    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var updates = new List<ChatResponseUpdate>();

        await foreach (var update in GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            updates.Add(update);
        }

        return updates.ToChatResponse();
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private static string BuildReply(string? question)
    {
        var echo = string.IsNullOrEmpty(question)
            ? "your message"
            : $"\"{question}\"";

        return $"This is the preview assistant. No language model is connected, so I cannot answer {echo} " +
               "for real. The page, streaming, the stop button and the conversation controls all work here. " +
               "Set a model provider in configuration to get live answers backed by your Fargo data.";
    }
}
