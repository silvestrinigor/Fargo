using Fargo.Core.Entities.Items;
using Fargo.Core.Units;
using UnitsNet;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to an item: its capacity band changed (container items only) or its partitions changed.
/// Append-only history owned by the item: deleting it deletes its events, so there is no deletion event.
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
}