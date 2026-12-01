namespace Fargo.Core.Events;

public enum ItemEventType : short
{
    Moviment = 1,

    Creation = 2,

    Deletion = 3,

    /// <summary>
    /// The net stock of a container, written by event retention in place of the older events it replaced. See
    /// <see cref="ItemEventCompaction"/>.
    /// </summary>
    OpeningBalance = 4
}
