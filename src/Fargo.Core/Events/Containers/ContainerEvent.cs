using Fargo.Core.Entities.Items;
using Fargo.Core.Units;
using UnitsNet;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to a container item. Append-only history owned by the item: deleting it deletes its events,
/// so there is no deletion event.
/// </summary>
/// <remarks>
/// Seeing the events of a container needs access to the item.
/// </remarks>
public class ContainerEvent : Event
{
    public Guid ContainerGuid { get; private init; }

    public Item Container { get; private init; }

    public ContainerEventType ContainerEventType { get; private init; }

    /// <summary>
    /// The band the container was reported in before.
    /// </summary>
    public CapacityBand PreviousBand { get; private init; }

    /// <summary>
    /// The band the container is in now.
    /// </summary>
    public CapacityBand NewBand { get; private init; }

    /// <summary>
    /// The mass inside the container, nested containers included, when the event was recorded.
    /// </summary>
    public Mass UsedMass => MeasurementUnits.ToMass(usedMassValue, usedMassUnit)!.Value;

    /// <summary>
    /// The maximum mass of the container when the event was recorded, in its own unit.
    /// </summary>
    public Mass MaxMass => MeasurementUnits.ToMass(maxMassValue, maxMassUnit)!.Value;

    // Stored as a value and a MassUnitType, like the maximum mass of a container article.
    private double? usedMassValue;

    private MassUnitType? usedMassUnit;

    private double? maxMassValue;

    private MassUnitType? maxMassUnit;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private ContainerEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private ContainerEvent(
        Item container,
        ContainerEventType type,
        CapacityBand previousBand,
        CapacityBand newBand,
        Mass usedMass,
        Mass maxMass,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(container);

        EventType = EventType.Container;

        ContainerGuid = container.Guid;
        Container = container;

        ContainerEventType = type;

        PreviousBand = previousBand;
        NewBand = newBand;

        usedMassUnit = MeasurementUnits.Of(usedMass.Unit).Type;
        usedMassValue = usedMass.Value;

        maxMassUnit = MeasurementUnits.Of(maxMass.Unit).Type;
        maxMassValue = maxMass.Value;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    /// <exception cref="ArgumentException">The bands are the same.</exception>
    /// <exception cref="Common.FargoCoreException">A mass is not in one of the defined mass units.</exception>
    public static ContainerEvent NewCapacityChangedEvent(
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

        return new(container, ContainerEventType.CapacityChanged, previousBand, newBand, usedMass, maxMass, occurredAt, actorGuid);
    }
}