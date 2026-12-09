using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Dtos.Items;

/// <param name="ActorGuid">
/// The actor that caused the event. The event is not removed with the actor, so the guid may name an actor that no
/// longer exists. It is the system actor for events no authenticated actor caused.
/// </param>
/// <param name="ItemGuid">
/// <see langword="null"/> for an event-tracked article. For an item, it stays after the item is deleted.
/// </param>
/// <param name="FromItemContainerGuid">
/// <see langword="null"/> when the event has no origin: a creation, an item that was loose, or an event recorded
/// before event-tracked stock had to be in a container. The container may have been deleted since.
/// </param>
/// <param name="ToItemContainerGuid">
/// <see langword="null"/> when the event has no destination: a deletion, an item that is loose, or an event recorded
/// before event-tracked stock had to be in a container. The container may have been deleted since.
/// </param>
/// <param name="Compaction">
/// For an <see cref="ArticleItemEventType.OpeningBalance"/>, why it exists: the compaction that replaced the older stock events
/// of the article with it. <see langword="null"/> for every other type.
/// </param>
/// <param name="ProducedAt">For the creation of an item, the production date given with it, if any.</param>
/// <param name="OperationGuid">
/// For a Consumed or Produced event, the assembly that recorded it (see /v1/assemblies). <see langword="null"/> for every other event.
/// </param>
public sealed record ArticleItemEventDto(
    Guid Guid,
    Guid ArticleGuid,
    Guid ActorGuid,
    ArticleItemEventType EventType,
    DateTimeOffset OccurredAt,
    Guid? ItemGuid,
    Scalar Quantity,
    Guid? FromItemContainerGuid,
    Guid? ToItemContainerGuid,
    ArticleItemEventCompactionDto? Compaction = null,
    DateTimeOffset? ProducedAt = null,
    Guid? OperationGuid = null
);

/// <param name="CompactedThrough">
/// The stock history horizon of the article: the opening balance replaces every stock event before it, and stock at an
/// earlier instant is no longer known.
/// </param>
/// <param name="CompactedEventCount">How many stock events the opening balances of the article replace.</param>
/// <param name="RetentionPeriod">The event retention the latest compaction used.</param>
/// <param name="PerformedAt">When the latest compaction ran.</param>
public sealed record ArticleItemEventCompactionDto(
    DateTimeOffset CompactedThrough,
    long CompactedEventCount,
    TimeSpan RetentionPeriod,
    DateTimeOffset PerformedAt
);

public static class ArticleItemEventDtoMapping
{
    public static ArticleItemEventDto ToDto(this ArticleItemEvent itemEvent, ArticleItemEventCompactionDto? compaction = null)
    {
        return new ArticleItemEventDto(
            itemEvent.Guid,
            itemEvent.ArticleGuid,
            itemEvent.ActorGuid,
            itemEvent.ArticleItemEventType,
            itemEvent.OccurredAt,
            itemEvent.ItemGuid,
            itemEvent.Quantity,
            itemEvent.FromItemContainerGuid,
            itemEvent.ToItemContainerGuid,
            itemEvent.ArticleItemEventType == ArticleItemEventType.OpeningBalance ? compaction : null,
            itemEvent.ProducedAt,
            itemEvent.OperationGuid);
    }

    public static ArticleItemEventCompactionDto ToDto(this ArticleItemEventCompaction compaction)
        => new(compaction.CompactedThrough, compaction.CompactedEventCount, compaction.RetentionPeriod, compaction.PerformedAt);
}
