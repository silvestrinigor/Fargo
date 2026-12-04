using Fargo.Application.IntegrationEvents;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;
using Fargo.Core.Units;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Text.Json.Nodes;

namespace Fargo.Infrastructure.Outbox;

/// <summary>
/// The kind of entity whose partitions decide who may see an event.
/// </summary>
internal enum PartitionOwnerKind
{
    Article,
    Actor,
    UserGroup,
    Partition,
    Item,
}

/// <param name="EventId"><see cref="Guid.Empty"/> for a deletion, which has no stored event.</param>
/// <param name="ActorGuid"><see langword="null"/> for a deletion: the caller is used.</param>
/// <param name="OccurredAt"><see langword="null"/> for a deletion: the save instant is used.</param>
internal sealed record DetectedEvent(
    Guid EventId,
    string EventType,
    string EntityType,
    Guid EntityGuid,
    PartitionOwnerKind OwnerKind,
    Guid OwnerGuid,
    Guid? ActorGuid,
    DateTimeOffset? OccurredAt,
    JsonObject? Data);

/// <summary>
/// Works out which integration events a pending save produces.
/// </summary>
/// <remarks>
/// <list type="bullet">
///   <item><description>
///     Every added stored event (article, item, user, user group, service account, partition and container events)
///     produces one event of the same type. Opening balances are skipped: compaction changes no stock.
///   </description></item>
///   <item><description>
///     A deleted article, user, service account, user group or partition produces <c>&lt;entity&gt;.deleted</c>. Its
///     events go with it, so there is no stored event to mirror. A deleted item needs nothing: the item deletion event
///     the handler records produces <c>item.deleted</c>.
///   </description></item>
/// </list>
/// Changes made outside the change tracker (raw SQL, <c>ExecuteUpdate</c>/<c>ExecuteDelete</c>, database cascades of
/// untracked rows) are not seen. Changes that record no stored event produce no message.
/// </remarks>
internal static class IntegrationEventDetector
{
    /// <summary>
    /// Requires change detection to have already run on <paramref name="changeTracker"/>.
    /// </summary>
    public static IReadOnlyList<DetectedEvent> Detect(ChangeTracker changeTracker)
    {
        ArgumentNullException.ThrowIfNull(changeTracker);

        var detected = new List<DetectedEvent>();

        foreach (var entry in changeTracker.Entries())
        {
            var item = entry.State switch
            {
                EntityState.Added => FromStoredEvent(entry.Entity),
                EntityState.Deleted => FromDeletion(entry.Entity),
                _ => null,
            };

            if (item is not null)
            {
                detected.Add(item);
            }
        }

        return detected;
    }

    private static DetectedEvent? FromStoredEvent(object entity) => entity switch
    {
        ArticleEvent e => Stored(
            e, IntegrationEventTypes.For(IntegrationEntityTypes.Article, e.ArticleEventType),
            IntegrationEntityTypes.Article, e.ArticleGuid, PartitionOwnerKind.Article, e.ArticleGuid,
            ChangedFields(e.ChangedFields)),

        ArticleItemEvent { ArticleItemEventType: ArticleItemEventType.OpeningBalance } => null,

        ArticleItemEvent e => Stored(
            e, ArticleItemEventTypeOf(e.ArticleItemEventType),
            e.ItemGuid is null ? IntegrationEntityTypes.Article : IntegrationEntityTypes.Item,
            e.ItemGuid ?? e.ArticleGuid,
            PartitionOwnerKind.Article, e.ArticleGuid,
            ItemData(e)),

        UserEvent e => Stored(
            e, IntegrationEventTypes.For(IntegrationEntityTypes.User, e.UserEventType),
            IntegrationEntityTypes.User, e.UserGuid, PartitionOwnerKind.Actor, e.UserGuid,
            ChangedFields(e.ChangedFields)),

        ServiceAccountEvent e => Stored(
            e, IntegrationEventTypes.For(IntegrationEntityTypes.ServiceAccount, e.ServiceAccountEventType),
            IntegrationEntityTypes.ServiceAccount, e.ServiceAccountGuid, PartitionOwnerKind.Actor, e.ServiceAccountGuid,
            ChangedFields(e.ChangedFields)),

        UserGroupEvent e => Stored(
            e, IntegrationEventTypes.For(IntegrationEntityTypes.UserGroup, e.UserGroupEventType),
            IntegrationEntityTypes.UserGroup, e.UserGroupGuid, PartitionOwnerKind.UserGroup, e.UserGroupGuid,
            ChangedFields(e.ChangedFields)),

        PartitionEvent e => Stored(
            e, IntegrationEventTypes.For(IntegrationEntityTypes.Partition, e.PartitionEventType),
            IntegrationEntityTypes.Partition, e.PartitionGuid, PartitionOwnerKind.Partition, e.PartitionGuid,
            ChangedFields(e.ChangedFields)),

        ItemEvent { ItemEventType: ItemEventType.CapacityChanged } e => Stored(
            e, IntegrationEventTypes.For(IntegrationEntityTypes.Container, e.ItemEventType),
            IntegrationEntityTypes.Container, e.ItemGuid, PartitionOwnerKind.Item, e.ItemGuid,
            new JsonObject
            {
                ["previousBand"] = e.PreviousBand.ToString(),
                ["newBand"] = e.NewBand.ToString(),
                ["usedMass"] = MassData(e.UsedMass!.Value),
                ["maxMass"] = MassData(e.MaxMass!.Value),
            }),

        ItemEvent e => Stored(
            e, IntegrationEventTypes.For(IntegrationEntityTypes.Item, e.ItemEventType),
            IntegrationEntityTypes.Item, e.ItemGuid, PartitionOwnerKind.Item, e.ItemGuid,
            ChangedFields([])),

        _ => null,
    };

    private static DetectedEvent? FromDeletion(object entity) => entity switch
    {
        Article article => Deleted(IntegrationEntityTypes.Article, article.Guid, PartitionOwnerKind.Article),
        Actor { ActorType: ActorType.User } actor => Deleted(IntegrationEntityTypes.User, actor.Guid, PartitionOwnerKind.Actor),
        Actor { ActorType: ActorType.Service } actor => Deleted(IntegrationEntityTypes.ServiceAccount, actor.Guid, PartitionOwnerKind.Actor),
        UserGroup userGroup => Deleted(IntegrationEntityTypes.UserGroup, userGroup.Guid, PartitionOwnerKind.UserGroup),
        Partition partition => Deleted(IntegrationEntityTypes.Partition, partition.Guid, PartitionOwnerKind.Partition),
        _ => null,
    };

    private static DetectedEvent Stored(
        Event storedEvent,
        string eventType,
        string entityType,
        Guid entityGuid,
        PartitionOwnerKind ownerKind,
        Guid ownerGuid,
        JsonObject? data)
        => new(
            storedEvent.Guid,
            eventType,
            entityType,
            entityGuid,
            ownerKind,
            ownerGuid,
            storedEvent.ActorGuid,
            storedEvent.OccurredAt,
            data);

    private static DetectedEvent Deleted(string entityType, Guid guid, PartitionOwnerKind ownerKind)
        => new(Guid.Empty, IntegrationEventTypes.Deleted(entityType), entityType, guid, ownerKind, guid, null, null, null);

    private static string ArticleItemEventTypeOf(ArticleItemEventType type) => type switch
    {
        ArticleItemEventType.Creation => IntegrationEventTypes.ItemCreated,
        ArticleItemEventType.Moviment => IntegrationEventTypes.ItemMoved,
        ArticleItemEventType.Deletion => IntegrationEventTypes.ItemDeleted,
        _ => IntegrationEventTypes.For(IntegrationEntityTypes.Item, type),
    };

    private static JsonObject ItemData(ArticleItemEvent e)
    {
        var data = new JsonObject
        {
            ["articleGuid"] = e.ArticleGuid,
            ["itemGuid"] = e.ItemGuid,
            ["quantity"] = e.Quantity.Value,
            ["fromItemContainerGuid"] = e.FromItemContainerGuid,
            ["toItemContainerGuid"] = e.ToItemContainerGuid,
        };

        // Only the creation of an item that has a production date carries it.
        if (e.ProducedAt is { } producedAt)
        {
            data["producedAt"] = producedAt;
        }

        return data;
    }

    private static JsonObject MassData(UnitsNet.Mass mass)
        => new() { ["value"] = mass.Value, ["unit"] = MeasurementUnits.Of(mass.Unit).Abbreviation };

    private static JsonObject? ChangedFields(string[] changedFields)
        => changedFields.Length == 0
            ? null
            : new JsonObject { ["changedFields"] = new JsonArray([.. changedFields.Select(f => (JsonNode?)f)]) };
}