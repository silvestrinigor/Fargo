using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Dtos.Containers;

/// <param name="ItemGuid">The item the event is about.</param>
/// <param name="ActorGuid">
/// The actor that caused the event. Capacity and expiry events are recorded by the maintenance service, so it is the
/// system actor; the other events are caused by the actor that changed the item. The guid is not a link: it may name
/// an actor that no longer exists.
/// </param>
/// <param name="FromItemContainerGuid">
/// The container the item left, for a moved, lost or consumed event. <see langword="null"/> when it was loose, and for
/// the other types. Not a link: the container may be deleted.
/// </param>
/// <param name="ToItemContainerGuid">
/// The container the item entered, for a created, moved, found or restored event. <see langword="null"/> when it is
/// loose, and for the other types. Not a link: the container may be deleted.
/// </param>
/// <param name="PreviousBand"><see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.</param>
/// <param name="NewBand"><see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.</param>
/// <param name="UsedMass">
/// The mass inside the container, nested containers included, when the event was recorded. In the unit of
/// <paramref name="MaxMass"/>. <see langword="null"/> unless the type is <see cref="ItemEventType.CapacityChanged"/>.
/// </param>
/// <param name="MaxMass">
/// The maximum mass of the container when the event was recorded. <see langword="null"/> unless the type is
/// <see cref="ItemEventType.CapacityChanged"/>.
/// </param>
/// <param name="CorrelationGuid">
/// Joins an item's event with the stock events of its containers from the same operation. <see langword="null"/> when
/// the event stands alone.
/// </param>
public sealed record ItemEventDto(
    Guid Guid,
    Guid ItemGuid,
    Guid ActorGuid,
    ItemEventType EventType,
    DateTimeOffset OccurredAt,
    Guid? FromItemContainerGuid,
    Guid? ToItemContainerGuid,
    CapacityBand? PreviousBand,
    CapacityBand? NewBand,
    Mass? UsedMass,
    Mass? MaxMass,
    Guid? CorrelationGuid
);

public static class ItemEventDtoMapping
{
    public static ItemEventDto ToDto(this ItemEvent itemEvent)
    {
        ArgumentNullException.ThrowIfNull(itemEvent);

        return new(
            itemEvent.Guid,
            itemEvent.ItemGuid,
            itemEvent.ActorGuid,
            itemEvent.ItemEventType,
            itemEvent.OccurredAt,
            itemEvent.FromItemContainerGuid,
            itemEvent.ToItemContainerGuid,
            itemEvent.PreviousBand,
            itemEvent.NewBand,
            itemEvent.UsedMass,
            itemEvent.MaxMass,
            itemEvent.CorrelationGuid);
    }
}
