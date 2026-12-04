namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>item_event_types</c> reference table, so the values are append-only.
/// There is no deletion event: the events of the item are deleted with it.
/// </remarks>
public enum ItemEventType : short
{
    /// <summary>
    /// The mass inside the container moved it into another <see cref="CapacityBand"/>.
    /// </summary>
    CapacityChanged = 1,

    /// <summary>
    /// The partitions the item belongs to changed.
    /// </summary>
    PartitionsChanged = 2,
}