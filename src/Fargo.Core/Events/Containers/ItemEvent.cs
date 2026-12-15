using Fargo.Core.Common;
using Fargo.Core.Entities.Items;
using Fargo.Core.Units;
using UnitsNet;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to an item: it was created, moved, lost, found or expired, its partitions changed, or its
/// capacity band changed (container items only). Append-only history owned by the item: deleting it deletes its events,
/// so there is no deletion event. The stock of a container is recorded separately, as a <see cref="StockEvent"/>.
/// </summary>
/// <remarks>
/// Seeing the events of an item needs access to the item.
/// </remarks>
public class ItemEvent : Event
{
    public Guid ItemGuid { get; private init; }

    public Item Item { get; private init; }

    public ItemEventType ItemEventType { get; private init; }

    /// <summary>
    /// The container the item left. <see langword="null"/> when it was loose, and for the types that record no movement.
    /// Not a foreign key, so the event keeps naming a container after it is deleted.
    /// </summary>
    public Guid? FromItemContainerGuid { get; private init; }

    /// <summary>
    /// The container the item entered. <see langword="null"/> when it is loose, and for the types that record no
    /// movement. Not a foreign key, so the event keeps naming a container after it is deleted.
    /// </summary>
    public Guid? ToItemContainerGuid { get; private init; }

    /// <summary>
    /// The band the container was reported in before. <see langword="null"/> unless the type is
    /// <see cref="ItemEventType.CapacityChanged"/>.
    /// </summary>
    public CapacityBand? PreviousBand { get; private init; }

    /// <summary>
    /// The band the container is in now. <see langword="null"/> unless the type is
    /// <see cref="ItemEventType.CapacityChanged"/>.
    /// </summary>
    public CapacityBand? NewBand { get; private init; }

    /// <summary>
    /// The mass inside the container, nested containers included, when the event was recorded.
    /// <see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.
    /// </summary>
    public Mass? UsedMass => MeasurementUnits.ToMass(usedMassValue, usedMassUnit);

    /// <summary>
    /// The maximum mass of the container when the event was recorded, in its own unit.
    /// <see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.
    /// </summary>
    public Mass? MaxMass => MeasurementUnits.ToMass(maxMassValue, maxMassUnit);

    /// <summary>
    /// For an <see cref="ItemEventType.Expired"/> event, whether the item had its own lost status when it expired.
    /// <see langword="null"/> for every other type.
    /// </summary>
    public bool? ExpiredWhileLost { get; private init; }

    /// <summary>
    /// For an <see cref="ItemEventType.Expired"/> event, whether the item was inside a lost container when it expired,
    /// so it was not counting as stock. <see langword="null"/> for every other type.
    /// </summary>
    public bool? ExpiredInsideLostContainer { get; private init; }

    /// <summary>
    /// Groups the events of one operation: an entity item's own event and the stock events of its containers. It is
    /// not unique. <see langword="null"/> when the event stands alone.
    /// </summary>
    public Guid? CorrelationGuid { get; private init; }

    // Stored as a value and a MassUnitType, like the maximum mass of a container article.
    private double? usedMassValue;

    private MassUnitType? usedMassUnit;

    private double? maxMassValue;

    private MassUnitType? maxMassUnit;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private ItemEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private ItemEvent(Item item, ItemEventType type, DateTimeOffset occurredAt, Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(item);

        EventType = EventType.Container;

        ItemGuid = item.Guid;
        Item = item;

        ItemEventType = type;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    private ItemEvent(
        Item container,
        CapacityBand previousBand,
        CapacityBand newBand,
        Mass usedMass,
        Mass maxMass,
        DateTimeOffset occurredAt,
        Guid actorGuid)
        : this(container, ItemEventType.CapacityChanged, occurredAt, actorGuid)
    {
        PreviousBand = previousBand;
        NewBand = newBand;

        usedMassUnit = MeasurementUnits.Of(usedMass.Unit).Type;
        usedMassValue = usedMass.Value;

        maxMassUnit = MeasurementUnits.Of(maxMass.Unit).Type;
        maxMassValue = maxMass.Value;
    }

    /// <exception cref="ArgumentException">The bands are the same.</exception>
    /// <exception cref="Common.FargoCoreException">A mass is not in one of the defined mass units.</exception>
    public static ItemEvent NewCapacityChangedEvent(
        Item container,
        CapacityBand previousBand,
        CapacityBand newBand,
        Mass usedMass,
        Mass maxMass,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        if (previousBand == newBand)
        {
            throw new ArgumentException("A capacity event needs a band change.", nameof(newBand));
        }

        return new(container, previousBand, newBand, usedMass, maxMass, occurredAt, actorGuid);
    }

    public static ItemEvent NewPartitionsChangedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
        => new(item, ItemEventType.PartitionsChanged, occurredAt, actorGuid);

    /// <summary>
    /// Records that <paramref name="item"/> was fixed in place. The item keeps its container and position.
    /// </summary>
    /// <remarks>
    /// Call it after the item is fixed.
    /// </remarks>
    public static ItemEvent NewFixedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
        => new(item, ItemEventType.Fixed, occurredAt, actorGuid);

    /// <summary>
    /// Records that <paramref name="item"/> was released. The item keeps its container and position.
    /// </summary>
    /// <remarks>
    /// Call it after the item is unfixed.
    /// </remarks>
    public static ItemEvent NewUnfixedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid)
        => new(item, ItemEventType.Unfixed, occurredAt, actorGuid);

    /// <summary>
    /// Records the creation of <paramref name="item"/>, inside its parent container if it has one.
    /// </summary>
    /// <remarks>
    /// Call it after the item is placed in its first container.
    /// </remarks>
    public static ItemEvent NewCreatedEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Created, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            ToItemContainerGuid = item.ParentItemContainerGuid,
        };

    /// <summary>
    /// Records that <paramref name="item"/> moved from <paramref name="fromContainerGuid"/> to its current parent
    /// container, or out of all containers.
    /// </summary>
    /// <remarks>
    /// Call it after the item is moved, with the parent it had before.
    /// </remarks>
    public static ItemEvent NewMovedEvent(Item item, Guid? fromContainerGuid, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Moved, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            FromItemContainerGuid = fromContainerGuid,
            ToItemContainerGuid = item.ParentItemContainerGuid,
        };

    /// <summary>
    /// Records that <paramref name="item"/> was lost in its container. The item keeps the container.
    /// </summary>
    /// <remarks>
    /// Call it after the item is marked lost.
    /// </remarks>
    public static ItemEvent NewLostEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Lost, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            FromItemContainerGuid = item.ParentItemContainerGuid,
        };

    /// <summary>
    /// Records that the lost <paramref name="item"/> was found, entering its parent container if it has one.
    /// </summary>
    /// <remarks>
    /// Call it after the item is marked found and placed.
    /// </remarks>
    public static ItemEvent NewFoundEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Found, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            ToItemContainerGuid = item.ParentItemContainerGuid,
        };

    /// <summary>
    /// Records that <paramref name="item"/> reached the end of its shelf life. The item stays where it is.
    /// </summary>
    /// <remarks>
    /// Caused by the system actor, because the maintenance service finds the expired items. <paramref name="whileLost"/>
    /// and <paramref name="insideLostContainer"/> record the item's stock state at the time, so the notices can say so.
    /// </remarks>
    public static ItemEvent NewExpiredEvent(Item item, DateTimeOffset occurredAt, bool whileLost, bool insideLostContainer)
        => new(item, ItemEventType.Expired, occurredAt, FargoCoreWellKnowGuids.SystemActorGuid)
        {
            ExpiredWhileLost = whileLost,
            ExpiredInsideLostContainer = insideLostContainer,
        };

    /// <summary>
    /// Records that <paramref name="item"/> was consumed as a kit component, leaving <paramref name="fromContainerGuid"/>
    /// for the kit item.
    /// </summary>
    /// <remarks>
    /// Call it after the item is consumed into the kit.
    /// </remarks>
    public static ItemEvent NewConsumedEvent(Item item, Guid? fromContainerGuid, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Consumed, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            FromItemContainerGuid = fromContainerGuid,
        };

    /// <summary>
    /// Records that the consumed <paramref name="item"/> was restored into its parent container when its kit was
    /// disassembled.
    /// </summary>
    /// <remarks>
    /// Call it after the item is restored and placed.
    /// </remarks>
    public static ItemEvent NewRestoredEvent(Item item, DateTimeOffset occurredAt, Guid actorGuid, Guid? correlationGuid = null)
        => new(item, ItemEventType.Restored, occurredAt, actorGuid)
        {
            CorrelationGuid = correlationGuid,
            ToItemContainerGuid = item.ParentItemContainerGuid,
        };
}
