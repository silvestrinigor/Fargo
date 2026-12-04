namespace Fargo.Core.Events;

public enum ArticleItemEventType : short
{
    Moviment = 1,

    Creation = 2,

    Deletion = 3,

    /// <summary>
    /// The net stock of a container, written by event retention in place of the older events it replaced. See
    /// <see cref="ArticleItemEventCompaction"/>.
    /// </summary>
    OpeningBalance = 4,

    /// <summary>
    /// Stock that cannot be found. Like a deletion it leaves its origin container, and unlike a deletion it can come back
    /// with <see cref="Found"/>. For an entity-tracked item it records the item leaving its container.
    /// </summary>
    Lost = 5,

    /// <summary>
    /// Lost stock that was found, entering its destination container, or no container for a loose item.
    /// </summary>
    Found = 6,

    /// <summary>
    /// An entity-tracked item reached the end of its shelf life. It records no movement: the item stays where it is.
    /// </summary>
    Expired = 7
}
