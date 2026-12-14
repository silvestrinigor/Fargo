namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>event_types</c> reference table, so the values are append-only. 0 was the
/// stock history of articles, replaced by the stock events of containers.
/// </remarks>
public enum EventType
{
    Article = 1,

    User = 2,

    UserGroup = 3,

    ServiceAccount = 4,

    Partition = 5,

    /// <summary>
    /// An item event: the history of an item only.
    /// </summary>
    Container = 6,

    /// <summary>
    /// A stock event: a change to the own stock of a container. Its own retention scope.
    /// </summary>
    Stock = 7
}
