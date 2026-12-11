namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>article_item_event_types</c> reference table. Value 7 was the expiry of an
/// item, which changes no stock and is now an <see cref="ItemEventType.Expired"/> item event.
/// </remarks>
public enum ArticleItemEventType : short
{
    /// <summary>
    /// A quantity moved from one container to another, or an entity-tracked item changed container.
    /// </summary>
    Moved = 1,

    /// <summary>
    /// A quantity entered stock in a container, or an entity-tracked item was created.
    /// </summary>
    Added = 2,

    /// <summary>
    /// A quantity left stock from a container, or an entity-tracked item was deleted.
    /// </summary>
    Removed = 3,

    /// <summary>
    /// The net stock of a container, written by event retention in place of the older events it replaced. See
    /// <see cref="ArticleItemEventCompaction"/>.
    /// </summary>
    OpeningBalance = 4,

    /// <summary>
    /// Stock that cannot be found. Like a removal it leaves its origin container, and unlike a removal it can come back
    /// with <see cref="Found"/>. For an entity-tracked item it records the item leaving its container.
    /// </summary>
    Lost = 5,

    /// <summary>
    /// Lost stock that was found, entering its destination container, or no container for a loose item.
    /// </summary>
    Found = 6,

    /// <summary>
    /// A quantity, or an entity-tracked item, consumed as a component when a kit was assembled. Like a removal it
    /// leaves active stock; it can come back with <see cref="Produced"/> when the kit is disassembled.
    /// </summary>
    Consumed = 8,

    /// <summary>
    /// A quantity, or an entity-tracked item, produced by assembling a kit, or restored by disassembling one. Like an
    /// addition it enters active stock.
    /// </summary>
    Produced = 9,

    /// <summary>
    /// A request-only type for <c>POST /article-item-events</c>: assemble whole kits in one container. It is never
    /// stored; the server expands it into a <see cref="Consumed"/> event for each component and one <see cref="Produced"/>
    /// event for the kit.
    /// </summary>
    Assembled = 10,

    /// <summary>
    /// A request-only type for <c>POST /article-item-events</c>: disassemble whole kits in one container. It is never
    /// stored; the server expands it into a <see cref="Consumed"/> event for the kit and one <see cref="Produced"/>
    /// event for each component.
    /// </summary>
    Disassembled = 11,
}
