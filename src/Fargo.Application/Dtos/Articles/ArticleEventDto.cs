using Fargo.Core.Events;

namespace Fargo.Application.Dtos.Articles;

/// <param name="ActorGuid">
/// The actor that caused the event. The event is not removed with the actor, so the guid may name an actor that no
/// longer exists. It is the system actor for events no authenticated actor caused.
/// </param>
/// <param name="ChangedFields">
/// For an edit, the names of the fields that changed, never their values. Empty for every other type.
/// </param>
public sealed record ArticleEventDto(
    Guid Guid,
    Guid ArticleGuid,
    Guid ActorGuid,
    ArticleEventType EventType,
    DateTimeOffset OccurredAt,
    IReadOnlyList<string> ChangedFields
);

public static class ArticleEventDtoMapping
{
    public static ArticleEventDto ToDto(this ArticleEvent articleEvent)
        => new(
            articleEvent.Guid,
            articleEvent.ArticleGuid,
            articleEvent.ActorGuid,
            articleEvent.ArticleEventType,
            articleEvent.OccurredAt,
            articleEvent.ChangedFields);
}
