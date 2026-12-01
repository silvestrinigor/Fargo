using Fargo.Core.Entities.Articles;

namespace Fargo.Core.Events;

/// <summary>
/// Something that happened to an article. Append-only history owned by the article: deleting the article
/// deletes its events, so there is no deletion event.
/// </summary>
public class ArticleEvent : Event
{
    public Guid ArticleGuid { get; private init; }

    public Article Article { get; private init; }

    public ArticleEventType ArticleEventType { get; private init; }

    /// <summary>
    /// For <see cref="ArticleEventType.Edited"/>, the names of the fields that changed (never their values).
    /// Empty for every other type.
    /// </summary>
    public IReadOnlyList<string> ChangedFields { get; private init; } = [];

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    // Required by EF Core.
    private ArticleEvent() { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

    private ArticleEvent(
        Article article,
        ArticleEventType articleEventType,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(article);

        EventType = EventType.Article;

        ArticleGuid = article.Guid;
        Article = article;

        ArticleEventType = articleEventType;
        ChangedFields = changedFields;

        OccurredAt = occurredAt;
        ActorGuid = actorGuid;
    }

    public static ArticleEvent NewCreatedEvent(Article article, DateTimeOffset occurredAt, Guid actorGuid)
        => new(article, ArticleEventType.Created, [], occurredAt, actorGuid);

    /// <exception cref="ArgumentException">No field is given.</exception>
    public static ArticleEvent NewEditedEvent(
        Article article,
        IReadOnlyList<string> changedFields,
        DateTimeOffset occurredAt,
        Guid actorGuid)
    {
        ArgumentNullException.ThrowIfNull(changedFields);

        if (changedFields.Count == 0)
        {
            throw new ArgumentException("An edit event must name at least one changed field.", nameof(changedFields));
        }

        return new(article, ArticleEventType.Edited, changedFields, occurredAt, actorGuid);
    }

    public static ArticleEvent NewActivatedEvent(Article article, DateTimeOffset occurredAt, Guid actorGuid)
        => new(article, ArticleEventType.Activated, [], occurredAt, actorGuid);

    public static ArticleEvent NewDeactivatedEvent(Article article, DateTimeOffset occurredAt, Guid actorGuid)
        => new(article, ArticleEventType.Deactivated, [], occurredAt, actorGuid);

    public static ArticleEvent NewPartitionsChangedEvent(Article article, DateTimeOffset occurredAt, Guid actorGuid)
        => new(article, ArticleEventType.PartitionsChanged, [], occurredAt, actorGuid);
}