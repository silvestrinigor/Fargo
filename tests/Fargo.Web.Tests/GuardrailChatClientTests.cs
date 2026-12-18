using Fargo.Web.Chat;
using Microsoft.Extensions.AI;
using System.Runtime.CompilerServices;

namespace Fargo.Web.Tests;

public class GuardrailChatClientTests
{
    [Fact]
    public async Task BlocksUnsafeInput_WithoutCallingTheModel()
    {
        var inner = new RecordingClient();
        var guard = new GuardrailChatClient(inner, new FakeSafety(allowed: false));

        await Assert.ThrowsAsync<ChatContentBlockedException>(async () =>
        {
            await foreach (var _ in guard.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "bad")]))
            {
            }
        });

        Assert.False(inner.Called);
    }

    [Fact]
    public async Task AllowsSafeInput_AndCallsTheModel()
    {
        var inner = new RecordingClient();
        var guard = new GuardrailChatClient(inner, new FakeSafety(allowed: true));

        var text = string.Empty;

        await foreach (var update in guard.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "hello")]))
        {
            text += update.Text;
        }

        Assert.True(inner.Called);
        Assert.Equal("ok", text);
    }

    [Fact]
    public async Task BlocksUnsafeOutput_OnNonStreamingCalls()
    {
        var inner = new RecordingClient();
        var guard = new GuardrailChatClient(inner, new FakeSafety(allowInput: true, allowOutput: false));

        await Assert.ThrowsAsync<ChatContentBlockedException>(() =>
            guard.GetResponseAsync([new ChatMessage(ChatRole.User, "hello")]));
    }

    private sealed class FakeSafety(bool allowInput, bool allowOutput) : IContentSafety
    {
        public FakeSafety(bool allowed) : this(allowed, allowed)
        {
        }

        private int _calls;

        public Task<SafetyVerdict> CheckAsync(string? text, CancellationToken cancellationToken = default)
        {
            var allowed = _calls++ == 0 ? allowInput : allowOutput;
            return Task.FromResult(allowed ? SafetyVerdict.Ok : SafetyVerdict.Blocked("test"));
        }
    }

    private sealed class RecordingClient : IChatClient
    {
        public bool Called { get; private set; }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Called = true;
            yield return new ChatResponseUpdate(ChatRole.Assistant, "ok");
            await Task.CompletedTask;
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Called = true;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
