using Microsoft.Extensions.AI;
using System.Runtime.CompilerServices;

namespace Fargo.Web.Chat;

/// <summary>
/// A pipeline stage that screens the user's message (and, for non-streaming calls, the reply) through
/// <see cref="IContentSafety"/>, throwing <see cref="ChatContentBlockedException"/> when it is unsafe.
/// </summary>
/// <remarks>
/// For streaming it screens the input only; the reply is streamed as it is produced, so output moderation there
/// relies on the provider's own streaming filter. It sits outside the tool-calling stage, so a blocked message never
/// reaches the model or the tools.
/// </remarks>
internal sealed class GuardrailChatClient(IChatClient inner, IContentSafety safety) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        await EnsureSafeAsync(LastUserText(messages), cancellationToken);

        var response = await base.GetResponseAsync(messages, options, cancellationToken);

        await EnsureSafeAsync(response.Text, cancellationToken);

        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await EnsureSafeAsync(LastUserText(messages), cancellationToken);

        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            yield return update;
        }
    }

    private async Task EnsureSafeAsync(string? text, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (!(await safety.CheckAsync(text, cancellationToken)).Allowed)
        {
            throw new ChatContentBlockedException();
        }
    }

    private static string? LastUserText(IEnumerable<ChatMessage> messages)
        => messages.LastOrDefault(m => m.Role == ChatRole.User)?.Text;
}
