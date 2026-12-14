using Fargo.Core.Events;

namespace Fargo.Infrastructure.Persistence.Entities;

/// <summary>
/// The stored mass of what is directly inside one container. Written only by raw SQL, never tracked by the context;
/// the type exists so the migrations know the table.
/// </summary>
/// <remarks>
/// Nested containers are not included, so a change deep in a hierarchy updates one row; the total of a container is the
/// sum over it and the containers inside it.
/// </remarks>
internal sealed class ItemContainerMetrics
{
    public Guid ContainerGuid { get; set; }

    /// <summary>
    /// Items and event-tracked stock directly inside the container. Without a known mass they count as zero.
    /// </summary>
    public double DirectContainedMassInGrams { get; set; }

    /// <summary>
    /// How many items, or event-tracked articles, directly inside the container have no mass.
    /// </summary>
    public int UnknownMassCount { get; set; }

    /// <summary>
    /// The volumes of the items and event-tracked stock directly inside the container. Without a
    /// known volume they count as zero.
    /// </summary>
    public double DirectContainedVolumeInCubicMillimeters { get; set; }

    /// <summary>
    /// How many items, or event-tracked articles, directly inside the container have no volume.
    /// </summary>
    public int UnknownVolumeCount { get; set; }

    /// <summary>
    /// The mass of the lost items directly inside the container, plus the lost balance of its event-tracked stock (lost
    /// minus found quantities) times the unit mass. Items and stock that are active are not in it: whether a container is
    /// itself lost is decided by the query, because it depends on the container the query starts from.
    /// </summary>
    public double DirectLostMassInGrams { get; set; }

    /// <summary>
    /// The volumes of the lost items directly inside the container and of its lost event-tracked stock.
    /// </summary>
    public double DirectLostVolumeInCubicMillimeters { get; set; }

    public DateTimeOffset CalculatedAt { get; set; }

    /// <summary>
    /// The capacity band of the last capacity event of the container, so a band is reported once and not on every
    /// recalculation.
    /// </summary>
    public CapacityBand LastReportedBand { get; set; }
}

/// <summary>
/// A container whose <see cref="ItemContainerMetrics"/> must be recalculated, because something inside it changed.
/// Filled by database triggers and emptied by the recalculation. Not a foreign key: a container can be deleted while
/// marked.
/// </summary>
internal sealed class ItemContainerMetricsMark
{
    public Guid ContainerGuid { get; set; }

    public DateTimeOffset MarkedAt { get; set; }
}
