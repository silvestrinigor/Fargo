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
}
