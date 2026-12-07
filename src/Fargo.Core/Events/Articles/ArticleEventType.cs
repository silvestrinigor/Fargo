namespace Fargo.Core.Events;

/// <remarks>
/// Stored in the database and in the <c>article_event_types</c> reference table, so the values are append-only.
/// There is no deletion event: the events of an article are deleted with it.
/// </remarks>
public enum ArticleEventType : short
{
    Created = 1,

    /// <summary>
    /// The article, or one of its parts (external id, dimensions, mass, shelf life, value score), was edited.
    /// </summary>
    Edited = 2,

    Activated = 3,

    Deactivated = 4,

    /// <summary>
    /// The partitions the article belongs to changed.
    /// </summary>
    PartitionsChanged = 5,
}
