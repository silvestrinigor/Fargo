using Fargo.Application.IntegrationEvents;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Informations;
using Fargo.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Text.Json.Nodes;

namespace Fargo.Infrastructure.Outbox;

/// <summary>
/// Adds an <see cref="OutboxMessage"/> for each integration event of a save, so the events are written in the same
/// database transaction as the change.
/// </summary>
/// <remarks>
/// <para>
/// Runs on every <c>SaveChanges</c>, whichever code path calls it, so a change cannot be saved without its event. If
/// the save fails, the messages are not written either; they stay tracked as added, and a retried save does not add
/// them a second time. See <see cref="IntegrationEventDetector"/> for which changes produce events. Publication can be
/// disabled per exact event type in <c>event_publication_settings</c>; domain events are still stored.
/// </para>
/// <para>
/// Each message carries the partitions the entity belonged to before or after the change: the links stored in the
/// database before the save, plus every tracked link of the entity. Reading the stored links makes the result
/// independent of whether the caller loaded the partitions.
/// </para>
/// <para>
/// Each message also carries the name of its entity (<see cref="IntegrationEventMessage.NameKey"/>), as the entity is when
/// it is saved: the new name after a rename, and the last one for a deletion. The change tracker supplies it; an entity
/// that is not tracked (for example the article of an item event) is read from the database.
/// </para>
/// </remarks>
/// <param name="currentActorGuid">
/// The authenticated caller, for deletions, which have no stored event naming the actor. <see langword="null"/>, or a
/// function that returns <see langword="null"/>, outside a request: the system actor is used.
/// </param>
public sealed class OutboxSaveChangesInterceptor(
    TimeProvider timeProvider,
    Func<Guid?>? currentActorGuid = null) : SaveChangesInterceptor
{

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is { } context && DetectEvents(context) is { Count: > 0 } allDetected)
        {
            var detected = PublishedEvents(context, allDetected);

            if (detected.Count == 0)
            {
                return result;
            }

            var stored = StoredLinks(context, detected).ToList();
            var names = TrackedNames(context, detected);

            foreach (var row in NameQueries(context, detected, names).SelectMany(query => query.ToList()))
            {
                names.TryAdd((row.Kind, row.Guid), row.Text);
            }

            EnqueueEvents(context, detected, stored, names);
        }

        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context && DetectEvents(context) is { Count: > 0 } allDetected)
        {
            var detected = await PublishedEventsAsync(context, allDetected, cancellationToken);

            if (detected.Count == 0)
            {
                return result;
            }

            var stored = StoredLinks(context, detected).ToList();

            var names = TrackedNames(context, detected);

            foreach (var query in NameQueries(context, detected, names))
            {
                foreach (var row in await query.ToListAsync(cancellationToken))
                {
                    names.TryAdd((row.Kind, row.Guid), row.Text);
                }
            }

            EnqueueEvents(context, detected, stored, names);
        }

        return result;
    }

    private static List<DetectedEvent> DetectEvents(DbContext context)
    {
        // SaveChanges detects changes after this interceptor runs; detect them now so the change tracker reflects every
        // pending change.
        context.ChangeTracker.DetectChanges();

        return [.. IntegrationEventDetector.Detect(context.ChangeTracker)];
    }

    private static List<DetectedEvent> PublishedEvents(DbContext context, IReadOnlyList<DetectedEvent> detected)
    {
        var eventTypes = detected.Select(x => x.EventType).Distinct().ToList();
        var disabled = context.Set<EventPublicationSetting>()
            .AsNoTracking()
            .Where(x => eventTypes.Contains(x.EventType) && !x.IsEnabled)
            .Select(x => x.EventType)
            .ToHashSet(StringComparer.Ordinal);

        return [.. detected.Where(x => !disabled.Contains(x.EventType))];
    }

    private static async Task<List<DetectedEvent>> PublishedEventsAsync(
        DbContext context,
        IReadOnlyList<DetectedEvent> detected,
        CancellationToken cancellationToken)
    {
        var eventTypes = detected.Select(x => x.EventType).Distinct().ToList();
        var disabled = (await context.Set<EventPublicationSetting>()
            .AsNoTracking()
            .Where(x => eventTypes.Contains(x.EventType) && !x.IsEnabled)
            .Select(x => x.EventType)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        return [.. detected.Where(x => !disabled.Contains(x.EventType))];
    }

    private static IEnumerable<PartitionLink> StoredLinks(DbContext context, IReadOnlyList<DetectedEvent> detected)
    {
        // Every kind except a partition carries partition membership in the shared entity_partitions table; a
        // partition's own events are seen through the partition itself.
        var kindByOwner = detected
            .Where(d => d.OwnerKind != PartitionOwnerKind.Partition)
            .GroupBy(d => d.OwnerGuid)
            .ToDictionary(g => g.Key, g => g.First().OwnerKind);

        if (kindByOwner.Count == 0)
        {
            return [];
        }

        var owners = kindByOwner.Keys.ToList();

        var links = context.Set<EntityPartition>().AsNoTracking()
            .Where(link => owners.Contains(link.EntityGuid))
            .Select(link => new { link.EntityGuid, link.PartitionGuid })
            .ToList();

        return [.. links.Select(link => new PartitionLink(kindByOwner[link.EntityGuid], link.EntityGuid, link.PartitionGuid))];
    }

    private void EnqueueEvents(
        DbContext context,
        IReadOnlyList<DetectedEvent> detected,
        IReadOnlyList<PartitionLink> storedLinks,
        IReadOnlyDictionary<(PartitionOwnerKind, Guid), string> names)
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
                WithName(item.Data, names.GetValueOrDefault((item.OwnerKind, item.OwnerGuid))));

            context.Add(OutboxMessage.FromEvent(message));
        }
    }

    private static JsonObject? WithName(JsonObject? data, string? name)
    {
        if (name is null)
        {
            return data;
        }

        var named = (JsonObject?)data?.DeepClone() ?? [];
        named[IntegrationEventMessage.NameKey] = name;

        return named;
    }

    private static Dictionary<(PartitionOwnerKind, Guid), string> TrackedNames(
        DbContext context,
        IReadOnlyList<DetectedEvent> detected)
    {
        var wanted = detected.Select(d => (d.OwnerKind, d.OwnerGuid)).ToHashSet();
        var names = new Dictionary<(PartitionOwnerKind, Guid), string>();
        var tracker = context.ChangeTracker;

        // The article names of all tracked articles, as an item is named after its article.
        var articleNames = tracker.Entries<Article>()
            .Where(entry => entry.State != EntityState.Detached)
            .ToDictionary(entry => entry.Entity.Guid, entry => entry.Entity.Name.Value);

        foreach (var (guid, name) in articleNames)
        {
            if (wanted.Contains((PartitionOwnerKind.Article, guid)))
            {
                names[(PartitionOwnerKind.Article, guid)] = name;
            }
        }

        foreach (var entry in tracker.Entries<Item>().Where(entry => entry.State != EntityState.Detached))
        {
            if (wanted.Contains((PartitionOwnerKind.Item, entry.Entity.Guid))
                && articleNames.TryGetValue(entry.Entity.ArticleGuid, out var articleName))
            {
                names[(PartitionOwnerKind.Item, entry.Entity.Guid)] = articleName;
            }
        }

        foreach (var entry in tracker.Entries<Actor>().Where(entry => entry.State != EntityState.Detached))
        {
            if (wanted.Contains((PartitionOwnerKind.Actor, entry.Entity.Guid)))
            {
                names[(PartitionOwnerKind.Actor, entry.Entity.Guid)] = entry.Entity.Nameid.Value;
            }
        }

        foreach (var entry in tracker.Entries<UserGroup>().Where(entry => entry.State != EntityState.Detached))
        {
            if (wanted.Contains((PartitionOwnerKind.UserGroup, entry.Entity.Guid)))
            {
                names[(PartitionOwnerKind.UserGroup, entry.Entity.Guid)] = entry.Entity.Nameid.Value;
            }
        }

        foreach (var entry in tracker.Entries<Partition>().Where(entry => entry.State != EntityState.Detached))
        {
            if (wanted.Contains((PartitionOwnerKind.Partition, entry.Entity.Guid)))
            {
                names[(PartitionOwnerKind.Partition, entry.Entity.Guid)] = entry.Entity.Name.Value;
            }
        }

        return names;
    }

    // The names the change tracker did not have. The converted name properties are read whole and unwrapped after the
    // query, as the database cannot translate a member of a value converted type.
    private static IEnumerable<IQueryable<NameRow>> NameQueries(
        DbContext context,
        IReadOnlyList<DetectedEvent> detected,
        IReadOnlyDictionary<(PartitionOwnerKind, Guid), string> known)
    {
        List<Guid> Missing(PartitionOwnerKind kind)
            => [.. detected
                .Where(d => d.OwnerKind == kind && !known.ContainsKey((kind, d.OwnerGuid)))
                .Select(d => d.OwnerGuid)
                .Distinct()];

        if (Missing(PartitionOwnerKind.Article) is { Count: > 0 } articles)
        {
            yield return context.Set<Article>().AsNoTracking()
                .Where(article => articles.Contains(article.Guid))
                .Select(article => new NameRow(PartitionOwnerKind.Article, article.Guid, article.Name));
        }

        if (Missing(PartitionOwnerKind.Item) is { Count: > 0 } items)
        {
            yield return context.Set<Item>().AsNoTracking()
                .Where(item => items.Contains(item.Guid))
                .Join(
                    context.Set<Article>().AsNoTracking(),
                    item => item.ArticleGuid,
                    article => article.Guid,
                    (item, article) => new NameRow(PartitionOwnerKind.Item, item.Guid, article.Name));
        }

        if (Missing(PartitionOwnerKind.Actor) is { Count: > 0 } actors)
        {
            yield return context.Set<Actor>().AsNoTracking()
                .Where(actor => actors.Contains(actor.Guid))
                .Select(actor => new NameRow(PartitionOwnerKind.Actor, actor.Guid, actor.Name));
        }

        if (Missing(PartitionOwnerKind.UserGroup) is { Count: > 0 } groups)
        {
            yield return context.Set<UserGroup>().AsNoTracking()
                .Where(group => groups.Contains(group.Guid))
                .Select(group => new NameRow(PartitionOwnerKind.UserGroup, group.Guid, group.Name));
        }

        if (Missing(PartitionOwnerKind.Partition) is { Count: > 0 } partitions)
        {
            yield return context.Set<Partition>().AsNoTracking()
                .Where(partition => partitions.Contains(partition.Guid))
                .Select(partition => new NameRow(PartitionOwnerKind.Partition, partition.Guid, partition.Name));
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

        // Tracked links cover partitions added in this save (not stored yet) and removed ones. All kinds share the
        // one entity_partitions table, so the owner's kind is recovered from the detected set by its guid.
        var keyByOwner = new Dictionary<Guid, (PartitionOwnerKind, Guid)>();

        foreach (var key in partitions.Keys)
        {
            keyByOwner[key.Item2] = key;
        }

        foreach (var entry in context.ChangeTracker.Entries<EntityPartition>())
        {
            if (entry.State != EntityState.Detached
                && keyByOwner.TryGetValue(entry.Entity.EntityGuid, out var key)
                && partitions.TryGetValue(key, out var set))
            {
                set.Add(entry.Entity.PartitionGuid);
            }
        }

        return partitions;
    }

    private sealed record PartitionLink(PartitionOwnerKind OwnerKind, Guid OwnerGuid, Guid PartitionGuid);

    private sealed record NameRow(PartitionOwnerKind Kind, Guid Guid, Name? Name)
    {
        public string Text => Name?.Value ?? string.Empty;
    }
}
