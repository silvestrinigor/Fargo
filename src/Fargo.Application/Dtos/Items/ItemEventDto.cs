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
public sealed record ItemEventDto(
    Guid Guid,
    Guid ArticleGuid,
    Guid ActorGuid,
    ItemEventType EventType,
    DateTimeOffset OccurredAt,
    Guid? ItemGuid,
    Scalar Quantity,
    Guid? FromItemContainerGuid,
    Guid? ToItemContainerGuid
);

public static class ItemEventDtoMapping
{
    public static ItemEventDto ToDto(this ItemEvent itemEvent)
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
            itemEvent.ToItemContainerGuid);
    }
}
