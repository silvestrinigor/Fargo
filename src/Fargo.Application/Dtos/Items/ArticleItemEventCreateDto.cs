using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Dtos.Items;

/// <remarks>
/// <see cref="EventType"/> selects which fields apply. Event-tracked stock always lives in a container, so the
/// containers are required: a movement needs <see cref="FromItemContainerGuid"/> and
/// <see cref="ToItemContainerGuid"/>; a creation needs <see cref="ItemContainerGuid"/> as its destination, and a deletion
/// needs it as its origin. Lost stock leaves the container it was in, like a deletion, and found stock enters one, like a
/// creation; both need <see cref="ItemContainerGuid"/> and the permission to mark items lost. Assembling and disassembling
/// an event-tracked kit (<see cref="ArticleItemEventType.Assembled"/> and <see cref="ArticleItemEventType.Disassembled"/>)
/// happen in one container, so they use only <see cref="ItemContainerGuid"/>, with <see cref="ArticleGuid"/> the kit and
/// <see cref="Quantity"/> the number of kits; they need the assemble permission and expand into the consumed and produced
/// events of the operation. Event-based stock is not unit-tracked, so one event can create or delete many units.
/// <see cref="ArticleGuid"/> is the article the event belongs to, which must be event-tracked.
/// </remarks>
/// <param name="ArticleGuid">The event-tracked article the stock belongs to.</param>
/// <param name="FromItemContainerGuid">Required for a movement: the container the stock leaves.</param>
/// <param name="ToItemContainerGuid">Required for a movement: the container the stock enters.</param>
/// <param name="ItemContainerGuid">
/// Required for a creation (the container the stock is created in) and a deletion (the container it is deleted from).
/// </param>
/// <param name="OccurredAt">
/// UTC. <see langword="null"/> makes the server record the current instant.
/// </param>
/// <param name="EnforceMaxMass">
/// For a creation or a movement, reject the event when the destination container would exceed its maximum mass (the
/// quantity times the article's mass). Off by default.
/// </param>
/// <param name="EnforceMaxVolume">
/// For a creation or a movement, reject the event when the destination container would exceed its maximum volume (the
/// quantity times the volume of the article). Off by default.
/// </param>
public sealed record ArticleItemEventCreateDto(
    Guid ArticleGuid,
    ArticleItemEventType EventType,
    Scalar Quantity,
    Guid? FromItemContainerGuid = null,
    Guid? ToItemContainerGuid = null,
    Guid? ItemContainerGuid = null,
    DateTimeOffset? OccurredAt = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);
