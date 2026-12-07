using System.Text.Json.Nodes;

namespace Fargo.Application.IntegrationEvents;

/// <summary>
/// The message published for every stored event, and for every deleted entity.
/// </summary>
/// <remarks>
/// <para>
/// The message identifies the change, not the state: consumers that need the current state read it through the API.
/// Delivery is at-least-once, so consumers must ignore an <see cref="EventId"/> they have already processed.
/// </para>
/// <para>
/// <see cref="PartitionGuids"/> lets a consumer decide who may learn about the change without reading the database: an
/// actor may see it when it can access at least one of them, the rule the API applies to reads of the entity. It holds
/// every partition the entity belonged to before or after the change, so actors that just lost access are told too. A
/// partition's own events name the partition itself. Item events name the partitions of the article, like the item
/// event reads.
/// </para>
/// </remarks>
/// <param name="EventId">
/// The guid of the stored event, so a consumer can find it in the API history. A deletion, which has no stored event,
/// gets a new guid.
/// </param>
/// <param name="EventType">One of the <see cref="IntegrationEventTypes"/>, also the routing key.</param>
/// <param name="OccurredAt">
/// UTC instant of the stored event (which an item event can back-date), or of the save for a deletion.
/// </param>
/// <param name="ActorGuid">
/// The actor that caused the change: the actor of the stored event, or the authenticated caller for a deletion. The
/// system actor when no user or service account caused it.
/// </param>
/// <param name="EntityType">One of the <see cref="IntegrationEntityTypes"/>.</param>
/// <param name="PartitionGuids">Partitions before or after the change, in ascending order.</param>
/// <param name="Data">
/// Details of the change, or <see langword="null"/>. An edit has <c>changedFields</c> (names only, never values). An
/// item event has <c>articleGuid</c>, <c>itemGuid</c>, <c>quantity</c>, <c>fromItemContainerGuid</c> and
/// <c>toItemContainerGuid</c>. Every event whose entity has a name also has <see cref="NameKey"/>, the name at the time of
/// the change (for an item or a container, the name of its article), which is the only way to name a deleted entity.
/// A consumer must ignore a key it does not know: keys are added without a new <see cref="SchemaVersion"/>.
/// </param>
public sealed record IntegrationEventMessage(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredAt,
    Guid ActorGuid,
    string EntityType,
    Guid EntityGuid,
    IReadOnlyList<Guid> PartitionGuids,
    JsonObject? Data = null)
{
    /// <summary>
    /// The version of the message format; increase it on any breaking change.
    /// </summary>
    /// <remarks>
    /// Version 2 added the partitions to article events. Version 3 is the common format of every entity: it adds
    /// <see cref="ActorGuid"/>, <see cref="EntityType"/>, <see cref="EntityGuid"/> (replacing <c>articleGuid</c>) and
    /// <see cref="Data"/>. Version 4 moves the stock events to <c>article-item.*</c>, about the article, and keeps
    /// <c>item.*</c> for the history of an entity-tracked item.
    /// </remarks>
    public const int SchemaVersion = 4;

    /// <summary>
    /// The key of the name of the entity in <see cref="Data"/>.
    /// </summary>
    public const string NameKey = "name";
}
