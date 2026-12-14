namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>item_event_types</c> reference table, so the values are append-only.
/// There is no deletion event: the events of the item are deleted with it. The stock side of the same changes is in
/// <see cref="ArticleItemEventType"/>, which keeps the deletion.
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

    /// <summary>
    /// The item was created, in its destination container or loose.
    /// </summary>
    Created = 3,

    /// <summary>
    /// The item changed container: from its origin, or from loose, to its destination, or out to loose.
    /// </summary>
    Moved = 4,

    /// <summary>
    /// The item was lost, leaving its origin container if it had one.
    /// </summary>
    Lost = 5,

    /// <summary>
    /// The lost item was found, entering its destination container, or loose.
    /// </summary>
    Found = 6,

    /// <summary>
    /// The item reached the end of its shelf life. It stays where it is, so the event has no containers.
    /// </summary>
    Expired = 7,

    /// <summary>
    /// The item was consumed as a kit component, leaving its origin container for the kit item.
    /// </summary>
    Consumed = 8,

    /// <summary>
    /// The consumed item was restored when its kit was disassembled, entering its destination container.
    /// </summary>
    Restored = 9,

    /// <summary>
    /// The item was fixed in place, so it can no longer be moved or removed from its container. It stays where it is.
    /// </summary>
    Fixed = 10,

    /// <summary>
    /// The item was released, so it can be moved and removed again. It stays where it is.
    /// </summary>
    Unfixed = 11,

    /// <summary>
    /// A quantity of event-tracked stock was added to the container. The event belongs to that container.
    /// </summary>
    StockAdded = 12,

    /// <summary>
    /// A quantity of event-tracked stock left the container for good.
    /// </summary>
    StockRemoved = 13,

    /// <summary>
    /// A quantity of event-tracked stock was moved to another container, which can be one nested inside this one. It
    /// decreases the own stock of this container. Its other half is a <see cref="StockMovedFrom"/> event of the
    /// destination, with the same correlation.
    /// </summary>
    StockMovedTo = 14,

    /// <summary>
    /// A quantity of event-tracked stock was moved here from another container, which can be the one this container is
    /// nested in. It increases the own stock of this container. Its other half is a <see cref="StockMovedTo"/> event of
    /// the origin, with the same correlation.
    /// </summary>
    StockMovedFrom = 15,

    /// <summary>
    /// A quantity of event-tracked stock was lost in the container. It can come back with <see cref="StockFound"/>.
    /// </summary>
    StockLost = 16,

    /// <summary>
    /// A quantity of lost event-tracked stock was found, entering the container.
    /// </summary>
    StockFound = 17,

    /// <summary>
    /// A quantity of event-tracked stock was consumed as a kit component, leaving the container.
    /// </summary>
    StockConsumed = 18,

    /// <summary>
    /// A quantity of event-tracked stock was produced in the container by assembling a kit, or restored by
    /// disassembling one.
    /// </summary>
    StockProduced = 19,

    /// <summary>
    /// The net stock of an article in the container, written by event retention in place of the older stock events it
    /// replaced.
    /// </summary>
    StockOpeningBalance = 20,
}
