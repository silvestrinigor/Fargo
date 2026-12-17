using Fargo.Web.Chat;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Fargo.Web.Tests;

public class ChatConversationStoreTests
{
    private static ChatConversationStore NewStore()
        => new(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));

    private static Conversation Conversation(string title, DateTimeOffset updatedAt)
        => new(Guid.NewGuid(), title, updatedAt, updatedAt,
            [new StoredMessage(StoredMessage.UserRole, "hi", [], updatedAt)]);

    [Fact]
    public async Task Save_ThenGet_RoundTripsTheConversation()
    {
        var store = NewStore();
        var user = Guid.NewGuid();
        var conversation = Conversation("First", DateTimeOffset.UtcNow);

        await store.SaveAsync(user, conversation);

        var loaded = await store.GetAsync(user, conversation.Id);

        Assert.NotNull(loaded);
        Assert.Equal("First", loaded!.Title);
        Assert.Single(loaded.Messages);
    }

    [Fact]
    public async Task List_ReturnsSummariesNewestFirst()
    {
        var store = NewStore();
        var user = Guid.NewGuid();
        var older = Conversation("Older", DateTimeOffset.UtcNow.AddHours(-2));
        var newer = Conversation("Newer", DateTimeOffset.UtcNow);

        await store.SaveAsync(user, older);
        await store.SaveAsync(user, newer);

        var list = await store.ListAsync(user);

        Assert.Collection(list,
            s => Assert.Equal("Newer", s.Title),
            s => Assert.Equal("Older", s.Title));
    }

    [Fact]
    public async Task Users_DoNotSeeEachOthersConversations()
    {
        var store = NewStore();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        await store.SaveAsync(a, Conversation("A's", DateTimeOffset.UtcNow));

        Assert.Empty(await store.ListAsync(b));
        Assert.Single(await store.ListAsync(a));
    }

    [Fact]
    public async Task Delete_RemovesTheConversationAndItsIndexEntry()
    {
        var store = NewStore();
        var user = Guid.NewGuid();
        var conversation = Conversation("Doomed", DateTimeOffset.UtcNow);

        await store.SaveAsync(user, conversation);
        await store.DeleteAsync(user, conversation.Id);

        Assert.Null(await store.GetAsync(user, conversation.Id));
        Assert.Empty(await store.ListAsync(user));
    }
}
