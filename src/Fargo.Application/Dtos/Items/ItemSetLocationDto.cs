namespace Fargo.Application.Dtos.Items;

/// <param name="EnforceMaxMass">
/// Reject the request when the destination container would exceed its maximum mass. Off by default: without it the
/// request succeeds even when the container ends up over its maximum.
/// </param>
/// <param name="EnforceMaxVolume">
/// Reject the request when the destination container would exceed its maximum volume. A moved container takes its own
/// volume only. Off by default.
/// </param>
public sealed record ItemSetLocationDto(Guid ParentItemContainerGuid, bool EnforceMaxMass = false, bool EnforceMaxVolume = false);
