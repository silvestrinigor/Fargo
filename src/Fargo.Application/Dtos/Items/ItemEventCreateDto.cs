using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Dtos.Items;

/// <remarks>
/// <see cref="EventType"/> selects which fields apply: a movement uses
/// <see cref="FromItemContainerGuid"/> and <see cref="ToItemContainerGuid"/>; a creation or deletion
/// uses <see cref="ItemContainerGuid"/>. Event-based stock is not unit-tracked, so one event can
/// create or delete many units. The article is not part of the body: it is the article in the request path.
/// </remarks>
/// <param name="FromItemContainerGuid">
/// <see langword="null"/> for a receipt from outside any container.
/// </param>
/// <param name="ToItemContainerGuid">
/// <see langword="null"/> for a dispatch to outside any container.
/// </param>
/// <param name="ItemContainerGuid"><see langword="null"/> when outside any container.</param>
/// <param name="OccurredAt">
/// UTC. <see langword="null"/> makes the server record the current instant.
/// </param>
public sealed record ItemEventCreateDto(
    ItemEventType EventType,
    Scalar Quantity,
    Guid? FromItemContainerGuid = null,
    Guid? ToItemContainerGuid = null,
    Guid? ItemContainerGuid = null,
    DateTimeOffset? OccurredAt = null
);
