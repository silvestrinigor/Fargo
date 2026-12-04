using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Dtos.Containers;

/// <param name="ContainerGuid">The container item the event is about.</param>
/// <param name="ActorGuid">
/// The actor that caused the event. Capacity events are recorded by the maintenance service, so it is the system actor.
/// The guid is not a link: it may name an actor that no longer exists.
/// </param>
/// <param name="UsedMass">
/// The mass inside the container, nested containers included, when the event was recorded. In the unit of
/// <paramref name="MaxMass"/>.
/// </param>
/// <param name="MaxMass">The maximum mass of the container when the event was recorded.</param>
public sealed record ItemEventDto(
    Guid Guid,
    Guid ContainerGuid,
    Guid ActorGuid,
    ItemEventType EventType,
    DateTimeOffset OccurredAt,
    CapacityBand PreviousBand,
    CapacityBand NewBand,
    Mass UsedMass,
    Mass MaxMass
);

public static class ItemEventDtoMapping
{
    public static ItemEventDto ToDto(this ItemEvent containerEvent)
    {
        ArgumentNullException.ThrowIfNull(containerEvent);

        return new(
            containerEvent.Guid,
            containerEvent.ContainerGuid,
            containerEvent.ActorGuid,
            containerEvent.ItemEventType,
            containerEvent.OccurredAt,
            containerEvent.PreviousBand,
            containerEvent.NewBand,
            containerEvent.UsedMass,
            containerEvent.MaxMass);
    }
}