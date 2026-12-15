namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>stock_event_types</c> reference table, so the values are append-only.
/// </remarks>
public enum StockEventType : short
{
    /// <summary>
    /// A quantity of event-tracked stock was added to the container. The event belongs to that container.
    /// </summary>
    StockAdded = 1,

    /// <summary>
    /// A quantity of event-tracked stock left the container for good.
    /// </summary>
    StockRemoved = 2,

    /// <summary>
    /// A quantity of event-tracked stock was moved to another container, which can be one nested inside this one. It
    /// decreases the own stock of this container. Its other half is a <see cref="StockMovedFrom"/> event of the
    /// destination, with the same correlation.
    /// </summary>
    StockMovedTo = 3,

    /// <summary>
    /// A quantity of event-tracked stock was moved here from another container, which can be the one this container is
    /// nested in. It increases the own stock of this container. Its other half is a <see cref="StockMovedTo"/> event of
    /// the origin, with the same correlation.
    /// </summary>
    StockMovedFrom = 4,

    /// <summary>
    /// A quantity of event-tracked stock was lost in the container. It can come back with <see cref="StockFound"/>.
    /// </summary>
    StockLost = 5,

    /// <summary>
    /// A quantity of lost event-tracked stock was found, entering the container.
    /// </summary>
    StockFound = 6,

    /// <summary>
    /// A quantity of event-tracked stock was consumed as a kit component, leaving the container.
    /// </summary>
    StockConsumed = 7,

    /// <summary>
    /// A quantity of event-tracked stock was produced in the container by assembling a kit, or restored by
    /// disassembling one.
    /// </summary>
    StockProduced = 8,

    /// <summary>
    /// The net stock of an article in the container, written by event retention in place of the older stock events it
    /// replaced.
    /// </summary>
    StockOpeningBalance = 9,
}
