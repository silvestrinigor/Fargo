using System.Runtime.CompilerServices;
using Fargo.Web.Chat;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Fargo.Web.Tests;

public class ChatServiceTests
{
    [Fact]
    public async Task SendAsync_SendsSystemPromptAndUserMessage_AndRecordsBothTurns()
    {
        var chat = new FakeChatClient(() => [Assistant("Hello there.")]);
        var service = Build(chat, out _, tools: []);

        var streamed = await Drain(service.SendAsync("Hi"));

        Assert.Equal("Hello there.", streamed);

        Assert.Collection(
            service.Messages,
            m => { Assert.Equal(StoredMessage.UserRole, m.Role); Assert.Equal("Hi", m.Text); },
            m => { Assert.Equal(StoredMessage.AssistantRole, m.Role); Assert.Equal("Hello there.", m.Text); });

        Assert.Equal(ChatRole.System, chat.LastMessages![0].Role);
        Assert.Contains(chat.LastMessages, m => m.Role == ChatRole.User && m.Text == "Hi");
    }

    [Fact]
    public async Task SendAsync_TellsTheModelHowToReferenceEntities()
    {
        var chat = new FakeChatClient(() => [Assistant("Hi.")]);
        var service = Build(chat, out _, tools: []);

        await Drain(service.SendAsync("hello"));

        Assert.Contains("{{kind:guid|Name}}", chat.LastMessages![0].Text);
    }

    [Fact]
    public async Task SendAsync_OffersTheProvidedTools_AndEnablesAutoToolMode()
    {
        var tool = AIFunctionFactory.Create(() => "ok", "fargo_articles_list");
        var chat = new FakeChatClient(() => [Assistant("Done.")]);
        var service = Build(chat, out _, tools: [tool]);

        await Drain(service.SendAsync("list articles"));

        Assert.Contains(chat.LastOptions!.Tools!, t => t.Name == "fargo_articles_list");
        Assert.Equal(ChatToolMode.Auto, chat.LastOptions.ToolMode);
    }

    [Fact]
    public async Task SendAsync_DisablesTools_WhenNoneAreAllowed()
    {
        var chat = new FakeChatClient(() => [Assistant("Hi.")]);
        var service = Build(chat, out _, tools: []);

        await Drain(service.SendAsync("hello"));

        Assert.Equal(ChatToolMode.None, chat.LastOptions!.ToolMode);
    }

    [Fact]
    public async Task SendAsync_TrimsModelContextToTheBudget_KeepingTheSystemPrompt()
    {
        var chat = new FakeChatClient(() => [Assistant("reply")]);
        var service = Build(chat, out _, tools: [], maxHistoryMessages: 2);

        for (var i = 0; i < 4; i++)
        {
            await Drain(service.SendAsync($"message {i}"));
        }

        // The model receives the system prompt plus at most the budget of recent messages, even though the full
        // conversation is kept for the UI.
        Assert.Equal(ChatRole.System, chat.LastMessages![0].Role);
        Assert.Equal(3, chat.LastMessages.Count);
        Assert.Equal(8, service.Messages.Count);
    }

    [Fact]
    public async Task SendAsync_PersistsTheConversation()
    {
        var chat = new FakeChatClient(() => [Assistant("saved")]);
        var service = Build(chat, out var store, tools: []);

        await Drain(service.SendAsync("remember this"));

        var summaries = await service.ListAsync();
        var summary = Assert.Single(summaries);
        Assert.Equal(service.CurrentConversationId, summary.Id);

        var stored = store.Items[summary.Id];
        Assert.Equal(2, stored.Messages.Count);
        Assert.Equal("remember this", stored.Title);
    }

    [Fact]
    public async Task LoadAsync_RestoresASavedConversation()
    {
        var chat = new FakeChatClient(() => [Assistant("x")]);
        var service = Build(chat, out var store, tools: []);

        var id = Guid.NewGuid();
        store.Items[id] = new Conversation(
            id, "Earlier", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            [new StoredMessage(StoredMessage.UserRole, "old question", [], DateTimeOffset.UtcNow)]);

        await service.LoadAsync(id);

        Assert.Equal(id, service.CurrentConversationId);
        Assert.Equal("old question", Assert.Single(service.Messages).Text);
    }

    [Fact]
    public async Task DeleteAsync_RemovesTheConversation_AndClearsTheActiveOne()
    {
        var chat = new FakeChatClient(() => [Assistant("hi")]);
        var service = Build(chat, out var store, tools: []);

        await Drain(service.SendAsync("hello"));
        var id = service.CurrentConversationId!.Value;

        await service.DeleteAsync(id);

        Assert.False(store.Items.ContainsKey(id));
        Assert.Null(service.CurrentConversationId);
        Assert.Empty(service.Messages);
    }

    [Fact]
    public async Task SendAsync_Throws_WhenTheModelStreamsNothing()
    {
        var chat = new FakeChatClient(() => []);
        var service = Build(chat, out var store, tools: []);

        await Assert.ThrowsAsync<ChatEmptyReplyException>(() => Drain(service.SendAsync("hello")));

        Assert.DoesNotContain(service.Messages, m => m.Role == StoredMessage.AssistantRole);
        Assert.Empty(store.Items);
    }

    [Fact]
    public async Task SendAsync_Throws_WhenTheReplyIsOnlyWhitespace()
    {
        var chat = new FakeChatClient(() => [Assistant("  "), Assistant("\n")]);
        var service = Build(chat, out _, tools: []);

        await Assert.ThrowsAsync<ChatEmptyReplyException>(() => Drain(service.SendAsync("hello")));
    }

    [Fact]
    public void StartNew_ClearsTheActiveConversation()
    {
        var chat = new FakeChatClient(() => [Assistant("hi")]);
        var service = Build(chat, out _, tools: []);

        service.StartNew();

        Assert.Null(service.CurrentConversationId);
        Assert.Empty(service.Messages);
    }

    private static ChatResponseUpdate Assistant(string text) => new(ChatRole.Assistant, text);

    private static ChatService Build(
        IChatClient chat, out FakeStore store, IReadOnlyList<AITool> tools, int maxHistoryMessages = 20)
    {
        store = new FakeStore();

        var options = Options.Create(new ChatFeatureOptions
        {
            Enabled = true,
            MaxHistoryMessages = maxHistoryMessages,
            RequestTimeoutSeconds = 30
        });

        return new ChatService(
            chat, new FakeToolProvider(tools), store, new FakeUser(), new ChatRateLimiter(options), options,
            NullLogger<ChatService>.Instance);
    }

    private static async Task<string> Drain(IAsyncEnumerable<ChatResponseUpdate> updates)
    {
        var text = string.Empty;

        await foreach (var update in updates)
        {
            text += update.Text;
        }

        return text;
    }

    private sealed class FakeUser : IChatUser
    {
        private readonly Guid _id = Guid.NewGuid();

        public Task<Guid> GetIdAsync(CancellationToken cancellationToken = default) => Task.FromResult(_id);
    }

    private sealed class FakeStore : IChatConversationStore
    {
        public Dictionary<Guid, Conversation> Items { get; } = [];

        public Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ConversationSummary>>(Items.Values
                .OrderByDescending(c => c.UpdatedAt)
                .Select(c => new ConversationSummary(c.Id, c.Title, c.UpdatedAt, c.Messages.Count))
                .ToList());

        public Task<Conversation?> GetAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
            => Task.FromResult(Items.GetValueOrDefault(conversationId));

        public Task SaveAsync(Guid userId, Conversation conversation, CancellationToken cancellationToken = default)
        {
            Items[conversation.Id] = conversation;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
        {
            Items.Remove(conversationId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeToolProvider(IReadOnlyList<AITool> tools) : IMcpToolProvider
    {
        public Task AuthorizeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<AITool>> GetToolsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(tools);
    }

    private sealed class FakeChatClient(Func<IReadOnlyList<ChatResponseUpdate>> updates) : IChatClient
    {
        public List<ChatMessage>? LastMessages { get; private set; }

        public ChatOptions? LastOptions { get; private set; }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastMessages = messages.ToList();
            LastOptions = options;

            foreach (var update in updates())
            {
                yield return update;
                await Task.Yield();
            }
        }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
