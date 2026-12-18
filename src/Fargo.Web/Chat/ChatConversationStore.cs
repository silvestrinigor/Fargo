using Microsoft.Extensions.Caching.Distributed;
using System.Collections.Concurrent;
using System.Text.Json;

namespace Fargo.Web.Chat;

/// <summary>
/// Persists a user's chat conversations, so the history survives a reload or a server restart.
/// </summary>
public interface IChatConversationStore
{
    Task<IReadOnlyList<ConversationSummary>> ListAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<Conversation?> GetAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);

    Task SaveAsync(Guid userId, Conversation conversation, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Stores conversations in the distributed cache (Redis), keyed by user. Each conversation is one entry; a per-user
/// index entry holds the summaries that drive the history list without reading every conversation.
/// </summary>
/// <remarks>
/// Durable across a web-app restart because the cache is out of process. To survive a cache restart too, give the
/// Redis resource a data volume. The index is read-modify-write, serialized per user so concurrent saves on one
/// circuit do not corrupt it.
/// </remarks>
public sealed class ChatConversationStore(IDistributedCache cache) : IChatConversationStore
{
    private const int MaxConversationsPerUser = 100;

    private static readonly TimeSpan Ttl = TimeSpan.FromDays(90);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Locks = new();

    public async Task<IReadOnlyList<ConversationSummary>> ListAsync(
        Guid userId, CancellationToken cancellationToken = default)
        => await ReadIndexAsync(userId, cancellationToken);

    public async Task<Conversation?> GetAsync(
        Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
    {
        var payload = await cache.GetAsync(ConversationKey(userId, conversationId), cancellationToken);

        return payload is null ? null : JsonSerializer.Deserialize<Conversation>(payload, Json);
    }

    public async Task SaveAsync(Guid userId, Conversation conversation, CancellationToken cancellationToken = default)
    {
        await WriteAsync(ConversationKey(userId, conversation.Id), conversation, cancellationToken);

        var gate = Locks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);

        try
        {
            var index = await ReadIndexAsync(userId, cancellationToken);

            var summary = new ConversationSummary(
                conversation.Id, conversation.Title, conversation.UpdatedAt, conversation.Messages.Count);

            var updated = index
                .Where(c => c.Id != conversation.Id)
                .Append(summary)
                .OrderByDescending(c => c.UpdatedAt)
                .ToList();

            // Drop the oldest beyond the cap, and delete their conversations so nothing is orphaned in the cache.
            foreach (var dropped in updated.Skip(MaxConversationsPerUser))
            {
                await cache.RemoveAsync(ConversationKey(userId, dropped.Id), cancellationToken);
            }

            await WriteAsync(IndexKey(userId), updated.Take(MaxConversationsPerUser).ToList(), cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task DeleteAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
    {
        await cache.RemoveAsync(ConversationKey(userId, conversationId), cancellationToken);

        var gate = Locks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);

        try
        {
            var index = await ReadIndexAsync(userId, cancellationToken);
            var updated = index.Where(c => c.Id != conversationId).ToList();

            await WriteAsync(IndexKey(userId), updated, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<List<ConversationSummary>> ReadIndexAsync(Guid userId, CancellationToken cancellationToken)
    {
        var payload = await cache.GetAsync(IndexKey(userId), cancellationToken);

        return payload is null
            ? []
            : JsonSerializer.Deserialize<List<ConversationSummary>>(payload, Json) ?? [];
    }

    private async Task WriteAsync<T>(string key, T value, CancellationToken cancellationToken)
        => await cache.SetAsync(
            key,
            JsonSerializer.SerializeToUtf8Bytes(value, Json),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = Ttl },
            cancellationToken);

    private static string IndexKey(Guid userId) => $"chat:index:{userId}";

    private static string ConversationKey(Guid userId, Guid conversationId) => $"chat:conv:{userId}:{conversationId}";
}
