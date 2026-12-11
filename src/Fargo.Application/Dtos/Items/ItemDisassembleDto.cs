namespace Fargo.Application.Dtos.Items;

/// <summary>
/// Takes one kit or pack item apart. Its components, restored or new, are placed in the container the kit item was in,
/// and the kit item is deleted.
/// </summary>
/// <param name="KitItemGuid">The active, entity-tracked kit or pack item to take apart. It must be directly inside a container.</param>
/// <param name="EnforceMaxMass">Reject the disassembly when the container would exceed its maximum mass. Off by default.</param>
/// <param name="EnforceMaxVolume">Reject the disassembly when the container would exceed its maximum volume. Off by default.</param>
public sealed record ItemDisassembleDto(
    Guid KitItemGuid,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);
