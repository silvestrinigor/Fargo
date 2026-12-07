using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Inbox;

public interface IInboxMessageRepository
{
    /// <summary>
    /// Records the message as received, committed at once. Returns <see langword="false"/> when a message with that id
    /// already exists, which is how a redelivery is recognized, also across instances.
    /// </summary>
    Task<bool> TryReceiveAsync(
        Guid messageId,
        Guid actorGuid,
        string messageType,
        string? correlationId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    Task<InboxMessageStatus?> GetStatusAsync(Guid messageId, CancellationToken cancellationToken = default);

    /// <returns><see langword="null"/> when no actor has that guid.</returns>
    Task<ActorType?> GetActorTypeAsync(Guid actorGuid, CancellationToken cancellationToken = default);

    Task MarkProcessedAsync(Guid messageId, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task MarkFailedAsync(Guid messageId, string error, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes processed and failed messages received before <paramref name="cutoff"/>; returns how many.
    /// </summary>
    Task<int> PurgeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default);
}
