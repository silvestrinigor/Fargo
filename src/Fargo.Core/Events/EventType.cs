namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>event_types</c> reference table, so the values are append-only. 0 was the
/// stock history of articles, replaced by the stock events of containers, which are item events.
/// </remarks>
public enum EventType
{
    Article = 1,

    User = 2,

    UserGroup = 3,

    ServiceAccount = 4,

    Partition = 5,

    /// <summary>
    /// An item event, the stock events of containers included.
    /// </summary>
    Container = 6
}
