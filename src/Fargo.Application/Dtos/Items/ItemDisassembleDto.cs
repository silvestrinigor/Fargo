namespace Fargo.Application.Dtos.Items;

/// <summary>
/// Takes one kit or pack item apart, in the container it sits in. For a normal entity-tracked kit or pack its
/// components, restored or new, are placed in that container and the kit item is deleted. For a cross-mode pack (an
/// entity-tracked pack of an event-tracked source) the pack's worth of source stock is produced in that container and
/// the pack item becomes a consumed item that a later assembly can restore.
/// </summary>
/// <param name="KitItemGuid">The active, entity-tracked kit or pack item to take apart. It must be directly inside a container.</param>
/// <param name="EnforceMaxMass">Reject the disassembly when the container would exceed its maximum mass. Off by default.</param>
/// <param name="EnforceMaxVolume">Reject the disassembly when the container would exceed its maximum volume. Off by default.</param>
public sealed record ItemDisassembleDto(
    Guid KitItemGuid,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);
