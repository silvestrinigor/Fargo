using Fargo.Core.Events;

namespace Fargo.Application.Dtos.Events;

/// <summary>
/// One event of any kind, light enough to list across kinds in one timeline. It says what happened, to which
/// entity, when and by whom; read the kind-specific details (changed fields, quantities, moved-from and moved-to
/// containers, capacity bands) from that kind's own endpoint, filtering by <see cref="EntityGuid"/>.
/// </summary>
/// <param name="Kind">The event kind, which also says which per-kind endpoint holds its details.</param>
/// <param name="EventType">
/// The kind's own event type number (an <c>ArticleEventType</c>, <c>StockEventType</c> and so on, by
/// <see cref="Kind"/>). A client words it with the metadata catalog of that kind.
/// </param>
/// <param name="EntityGuid">
/// The entity the event happened to: the article, item, partition, user, user group or service account, and the
/// container for a stock event.
/// </param>
/// <param name="ArticleGuid">The stocked article, set only for a stock event; <see langword="null"/> otherwise.</param>
/// <param name="ActorGuid">
/// The actor that caused the event, or the system actor. The guid is not a link: it may name an actor that no
/// longer exists.
/// </param>
/// <param name="CorrelationGuid">
/// Joins the events of one operation (the two halves of a stock move, a kit assembly, an item event and the stock
/// events of its containers). Set only on item and stock events. <see langword="null"/> when the event stands alone.
/// </param>
public sealed record EventSummaryDto(
    Guid Guid,
    EventType Kind,
    int EventType,
    Guid EntityGuid,
    Guid? ArticleGuid,
    Guid ActorGuid,
    DateTimeOffset OccurredAt,
    Guid? CorrelationGuid
);
