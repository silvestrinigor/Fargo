using Fargo.Application.IntegrationEvents;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.UserGroups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fargo.Infrastructure.Outbox;

/// <summary>
/// Adds an <see cref="OutboxMessage"/> for each integration event of a save, so the events are written in the same
/// database transaction as the change.
/// </summary>
/// <remarks>
/// <para>
/// Runs on every <c>SaveChanges</c>, whichever code path calls it, so a change cannot be saved without its event. If
/// the save fails, the messages are not written either; they stay tracked as added, and a retried save does not add
/// them a second time. See <see cref="IntegrationEventDetector"/> for which changes produce events, and
/// <see cref="OutboxEventOptions"/> for the ones turned off.
/// </para>
/// <para>
/// Each message carries the partitions the entity belonged to before or after the change: the links stored in the
/// database before the save, plus every tracked link of the entity. Reading the stored links makes the result
/// independent of whether the caller loaded the partitions.
/// </para>
/// </remarks>
/// <param name="currentActorGuid">
/// The authenticated caller, for deletions, which have no stored event naming the actor. <see langword="null"/>, or a
/// function that returns <see langword="null"/>, outside a request: the system actor is used.
/// </param>
public sealed class OutboxSaveChangesInterceptor(
    TimeProvider timeProvider,
    OutboxEventOptions? options = null,
    Func<Guid?>? currentActorGuid = null) : SaveChangesInterceptor
{
    private readonly OutboxEventOptions options = options ?? new OutboxEventOptions();

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is { } context && DetectEvents(context) is { Count: > 0 } detected)
        {
            var stored = StoredLinks(context, detected).ToList();

            EnqueueEvents(context, detected, stored);
        }

        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context && DetectEvents(context) is { Count: > 0 } detected)
        {
            var stored = new List<PartitionLink>();

            foreach (var query in StoredLinkQueries(context, detected))
            {
                stored.AddRange(await query.ToListAsync(cancellationToken));
            }

            EnqueueEvents(context, detected, stored);
        }

        return result;
    }

    private List<DetectedEvent> DetectEvents(DbContext context)
    {
        // SaveChanges detects changes after this interceptor runs; detect them now so the change tracker reflects every
        // pending change.
        context.ChangeTracker.DetectChanges();

        return [.. IntegrationEventDetector.Detect(context.ChangeTracker).Where(e => options.IsEnabled(e.EventType))];
    }

    private static IEnumerable<PartitionLink> StoredLinks(DbContext context, IReadOnlyList<DetectedEvent> detected)
        => StoredLinkQueries(context, detected).SelectMany(query => query.ToList());

    private static IEnumerable<IQueryable<PartitionLink>> StoredLinkQueries(
        DbContext context,
        IReadOnlyList<DetectedEvent> detected)
    {
        List<Guid> Owners(PartitionOwnerKind kind)
            => [.. detected.Where(d => d.OwnerKind == kind).Select(d => d.OwnerGuid).Distinct()];

        if (Owners(PartitionOwnerKind.Article) is { Count: > 0 } articles)
        {
            yield return context.Set<ArticlePartition>().AsNoTracking()
                .Where(link => articles.Contains(link.ArticleGuid))
                .Select(link => new PartitionLink(PartitionOwnerKind.Article, link.ArticleGuid, link.PartitionGuid));
        }

        if (Owners(PartitionOwnerKind.Actor) is { Count: > 0 } actors)
        {
            yield return context.Set<ActorPartition>().AsNoTracking()
                .Where(link => actors.Contains(link.ActorGuid))
                .Select(link => new PartitionLink(PartitionOwnerKind.Actor, link.ActorGuid, link.PartitionGuid));
        }

        if (Owners(PartitionOwnerKind.Item) is { Count: > 0 } items)
        {
            yield return context.Set<ItemPartition>().AsNoTracking()
                .Where(link => items.Contains(link.ItemGuid))
                .Select(link => new PartitionLink(PartitionOwnerKind.Item, link.ItemGuid, link.PartitionGuid));
        }

        if (Owners(PartitionOwnerKind.UserGroup) is { Count: > 0 } groups)
        {
            yield return context.Set<UserGroupPartition>().AsNoTracking()
                .Where(link => groups.Contains(link.UserGroupGuid))
                .Select(link => new PartitionLink(PartitionOwnerKind.UserGroup, link.UserGroupGuid, link.PartitionGuid));
        }
    }

    private void EnqueueEvents(DbContext context, IReadOnlyList<DetectedEvent> detected, IReadOnlyList<PartitionLink> storedLinks)
    {
        var partitions = CollectPartitions(context, detected, storedLinks);

        // Messages queued by an earlier, failed attempt of this save are still tracked as added; do not queue the same
        // event twice. A stored event is known by its guid, a deletion by its type and entity.
        var pending = context.ChangeTracker
            .Entries<OutboxMessage>()
            .Where(e => e.State == EntityState.Added)
            .Select(e => e.Entity)
            .ToList();

        var pendingIds = pending.Select(m => m.EventId).ToHashSet();
        var pendingDeletions = pending.Select(m => (m.EventType, m.AggregateGuid)).ToHashSet();

        var savedAt = timeProvider.GetUtcNow();
        Guid? caller = null;
        var callerResolved = false;

        foreach (var item in detected)
        {
            var isDeletion = item.EventId == Guid.Empty;

            if (isDeletion ? !pendingDeletions.Add((item.EventType, item.EntityGuid)) : !pendingIds.Add(item.EventId))
            {
                continue;
            }

            if (isDeletion && !callerResolved)
            {
                caller = currentActorGuid?.Invoke() is { } guid && guid != Guid.Empty ? guid : null;
                callerResolved = true;
            }

            var message = new IntegrationEventMessage(
                isDeletion ? Guid.CreateVersion7(savedAt) : item.EventId,
                item.EventType,
                item.OccurredAt ?? savedAt,
                item.ActorGuid ?? caller ?? FargoCoreWellKnowGuids.SystemActorGuid,
                item.EntityType,
                item.EntityGuid,
                [.. partitions[(item.OwnerKind, item.OwnerGuid)].Order()],
                item.Data);

            context.Add(OutboxMessage.FromEvent(message));
        }
    }

    private static Dictionary<(PartitionOwnerKind, Guid), HashSet<Guid>> CollectPartitions(
        DbContext context,
        IReadOnlyList<DetectedEvent> detected,
        IReadOnlyList<PartitionLink> storedLinks)
    {
        var partitions = detected
            .Select(d => (d.OwnerKind, d.OwnerGuid))
            .Distinct()
            .ToDictionary(owner => owner, _ => new HashSet<Guid>());

        // A partition's own events are visible through the partition itself.
        foreach (var (kind, guid) in partitions.Keys.Where(k => k.Item1 == PartitionOwnerKind.Partition))
        {
            partitions[(kind, guid)].Add(guid);
        }

        foreach (var link in storedLinks)
        {
            partitions[(link.OwnerKind, link.OwnerGuid)].Add(link.PartitionGuid);
        }

        // Tracked links cover partitions added in this save (not stored yet) and removed ones.
        void AddTracked<TLink>(PartitionOwnerKind kind, Func<TLink, Guid> owner, Func<TLink, Guid> partition)
            where TLink : class
        {
            foreach (var entry in context.ChangeTracker.Entries<TLink>())
            {
                if (entry.State != EntityState.Detached
                    && partitions.TryGetValue((kind, owner(entry.Entity)), out var set))
                {
                    set.Add(partition(entry.Entity));
                }
            }
        }

        AddTracked<ArticlePartition>(PartitionOwnerKind.Article, l => l.ArticleGuid, l => l.PartitionGuid);
        AddTracked<ActorPartition>(PartitionOwnerKind.Actor, l => l.ActorGuid, l => l.PartitionGuid);
        AddTracked<ItemPartition>(PartitionOwnerKind.Item, l => l.ItemGuid, l => l.PartitionGuid);
        AddTracked<UserGroupPartition>(PartitionOwnerKind.UserGroup, l => l.UserGroupGuid, l => l.PartitionGuid);

        return partitions;
    }

    private sealed record PartitionLink(PartitionOwnerKind OwnerKind, Guid OwnerGuid, Guid PartitionGuid);
}
