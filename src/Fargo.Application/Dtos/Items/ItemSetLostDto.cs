namespace Fargo.Application.Dtos.Items;

/// <param name="IsLost">
/// <see langword="true"/> to mark the item lost, <see langword="false"/> to mark it found. Asking for the state the item
/// already has does nothing.
/// </param>
/// <param name="ParentItemContainerGuid">
/// Only when marking found: the container to put the item in. Without it the item goes back to the container it was lost
/// from, or stays loose when that container is gone or is itself lost.
/// </param>
/// <param name="EnforceMaxMass">
/// Only when marking found into a container: reject the request when the container would exceed its maximum mass. Off by
/// default.
/// </param>
/// <param name="EnforceMaxVolume">
/// Only when marking found into a container: reject the request when the container would exceed its maximum volume. Off by
/// default.
/// </param>
public sealed record ItemSetLostDto(
    bool IsLost,
    Guid? ParentItemContainerGuid = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);
