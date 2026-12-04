using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Dtos.Containers;

/// <param name="ItemGuid">The item the event is about.</param>
/// <param name="ActorGuid">
/// The actor that caused the event. Capacity events are recorded by the maintenance service, so it is the system actor;
/// a partitions event is caused by the actor that changed the partitions.
/// The guid is not a link: it may name an actor that no longer exists.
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
public sealed record ItemEventDto(
    Guid Guid,
    Guid ItemGuid,
    Guid ActorGuid,
    ItemEventType EventType,
    DateTimeOffset OccurredAt,
    CapacityBand? PreviousBand,
    CapacityBand? NewBand,
    Mass? UsedMass,
    Mass? MaxMass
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
            itemEvent.PreviousBand,
            itemEvent.NewBand,
            itemEvent.UsedMass,
            itemEvent.MaxMass);
    }
}