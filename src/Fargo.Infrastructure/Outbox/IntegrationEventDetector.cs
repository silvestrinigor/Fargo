using Fargo.Application.IntegrationEvents;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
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
///     Every added stored event (article, item, user, user group, service account and partition events) produces one
///     event of the same type. Item events are <c>item.*</c>, about the item. A stock event is <c>stock.*</c> about
///     its container, so a stock move publishes one message per container. Opening balances are skipped: compaction
///     changes no stock.
///   </description></item>
///   <item><description>
///     A deleted article, item, user, service account, user group or partition produces <c>&lt;entity&gt;.deleted</c>.
///     Its events go with it, so there is no stored event to mirror. The item handlers delete the items inside a
///     deleted container through the change tracker, so each of them produces its own <c>item.deleted</c>.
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
            switch (entry.State)
            {
                case EntityState.Added:
                    detected.AddRange(FromStoredEvent(entry.Entity));
                    break;

                case EntityState.Deleted when FromDeletion(entry.Entity) is { } deletion:
                    detected.Add(deletion);
                    break;
            }
        }

        return detected;
    }

    private static IEnumerable<DetectedEvent> FromStoredEvent(object entity)
    {
        if (FromStoredEventOfItsType(entity) is { } stored)
        {
            yield return stored;
        }
    }

    private static DetectedEvent? FromStoredEventOfItsType(object entity) => entity switch
    {
        ArticleEvent e => Stored(
            e, IntegrationEventTypes.For(IntegrationEntityTypes.Article, e.ArticleEventType),
            IntegrationEntityTypes.Article, e.ArticleGuid, PartitionOwnerKind.Article, e.ArticleGuid,
            ChangedFields(e.ChangedFields)),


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
            ItemData(e)),

        // Opening balances are skipped: compaction changes no stock.
        StockEvent { StockEventType: StockEventType.StockOpeningBalance } => null,

        StockEvent e => Stored(
            e, IntegrationEventTypes.ForStock(e.StockEventType),
            IntegrationEntityTypes.Stock, e.ContainerGuid, PartitionOwnerKind.Item, e.ContainerGuid,
            StockData(e)),

        _ => null,
    };

    private static DetectedEvent? FromDeletion(object entity) => entity switch
    {
        Article article => Deleted(IntegrationEntityTypes.Article, article.Guid, PartitionOwnerKind.Article),
        Actor { ActorType: ActorType.User } actor => Deleted(IntegrationEntityTypes.User, actor.Guid, PartitionOwnerKind.Actor),
        Actor { ActorType: ActorType.Service } actor => Deleted(IntegrationEntityTypes.ServiceAccount, actor.Guid, PartitionOwnerKind.Actor),
        UserGroup userGroup => Deleted(IntegrationEntityTypes.UserGroup, userGroup.Guid, PartitionOwnerKind.UserGroup),
        Partition partition => Deleted(IntegrationEntityTypes.Partition, partition.Guid, PartitionOwnerKind.Partition),
        Item item => Deleted(IntegrationEntityTypes.Item, item.Guid, PartitionOwnerKind.Item, new JsonObject { ["articleGuid"] = item.ArticleGuid }),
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

    private static DetectedEvent Deleted(string entityType, Guid guid, PartitionOwnerKind ownerKind, JsonObject? data = null)
        => new(Guid.Empty, IntegrationEventTypes.Deleted(entityType), entityType, guid, ownerKind, guid, null, null, data);

    // The article is known only when the item is loaded, which it is for every event a handler records.
    private static JsonObject? ItemData(ItemEvent e)
    {
        var data = new JsonObject();

        if (e.Item is { } item)
        {
            data["articleGuid"] = item.ArticleGuid;
        }

        if (e.CorrelationGuid is { } correlationGuid)
        {
            data["correlationGuid"] = correlationGuid;
        }

        if (e.ItemEventType is ItemEventType.Created or ItemEventType.Moved or ItemEventType.Lost or ItemEventType.Found or ItemEventType.Consumed or ItemEventType.Restored)
        {
            data["fromItemContainerGuid"] = e.FromItemContainerGuid;
            data["toItemContainerGuid"] = e.ToItemContainerGuid;
        }

        if (e is { ItemEventType: ItemEventType.Created, Item.ProducedAt: { } producedAt })
        {
            data["producedAt"] = producedAt;
        }

        if (e.ItemEventType is ItemEventType.Expired)
        {
            data["whileLost"] = e.ExpiredWhileLost;
            data["insideLostContainer"] = e.ExpiredInsideLostContainer;
        }

        return data.Count == 0 ? null : data;
    }

    // A stock event names its stocked article, quantity, effect and correlation, and nothing about other containers
    // or items.
    private static JsonObject StockData(StockEvent e)
        => new()
        {
            ["articleGuid"] = e.ArticleGuid,
            ["quantity"] = e.Quantity.Value,
            ["stockEffect"] = e.StockEffect.ToString(),
            ["correlationGuid"] = e.CorrelationGuid,
        };

    private static JsonObject MassData(UnitsNet.Mass mass)
        => new() { ["value"] = mass.Value, ["unit"] = MeasurementUnits.Of(mass.Unit).Abbreviation };

    private static JsonObject? ChangedFields(string[] changedFields)
        => changedFields.Length == 0
            ? null
            : new JsonObject { ["changedFields"] = new JsonArray([.. changedFields.Select(f => (JsonNode?)f)]) };
}
