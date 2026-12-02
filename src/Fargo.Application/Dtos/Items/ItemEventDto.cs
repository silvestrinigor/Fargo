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
/// For an <see cref="ItemEventType.OpeningBalance"/>, why it exists: the compaction that replaced the older stock events
/// of the article with it. <see langword="null"/> for every other type.
/// </param>
/// <param name="ProducedAt">For the creation of an item, the production date given with it, if any.</param>
public sealed record ItemEventDto(
    Guid Guid,
    Guid ArticleGuid,
    Guid ActorGuid,
    ItemEventType EventType,
    DateTimeOffset OccurredAt,
    Guid? ItemGuid,
    Scalar Quantity,
    Guid? FromItemContainerGuid,
    Guid? ToItemContainerGuid,
    ItemEventCompactionDto? Compaction = null,
    DateTimeOffset? ProducedAt = null
);

/// <param name="CompactedThrough">
/// The stock history horizon of the article: the opening balance replaces every stock event before it, and stock at an
/// earlier instant is no longer known.
/// </param>
/// <param name="CompactedEventCount">How many stock events the opening balances of the article replace.</param>
/// <param name="RetentionPeriod">The event retention the latest compaction used.</param>
/// <param name="PerformedAt">When the latest compaction ran.</param>
public sealed record ItemEventCompactionDto(
    DateTimeOffset CompactedThrough,
    long CompactedEventCount,
    TimeSpan RetentionPeriod,
    DateTimeOffset PerformedAt
);

public static class ItemEventDtoMapping
{
    public static ItemEventDto ToDto(this ItemEvent itemEvent, ItemEventCompactionDto? compaction = null)
    {
        return new ItemEventDto(
            itemEvent.Guid,
            itemEvent.ArticleGuid,
            itemEvent.ActorGuid,
            itemEvent.ItemEventType,
            itemEvent.OccurredAt,
            itemEvent.ItemGuid,
            itemEvent.Quantity,
            itemEvent.FromItemContainerGuid,
            itemEvent.ToItemContainerGuid,
            itemEvent.ItemEventType == ItemEventType.OpeningBalance ? compaction : null,
            itemEvent.ProducedAt);
    }

    public static ItemEventCompactionDto ToDto(this ItemEventCompaction compaction)
        => new(compaction.CompactedThrough, compaction.CompactedEventCount, compaction.RetentionPeriod, compaction.PerformedAt);
}
