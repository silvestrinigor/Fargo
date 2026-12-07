namespace Fargo.Application.Dtos.Items;

/// <param name="EnforceMaxMass">
/// Reject the request when the destination container would exceed its maximum mass. Off by default: without it the
/// request succeeds even when the container ends up over its maximum.
/// </param>
/// <param name="EnforceMaxVolume">
/// Reject the request when the destination container would exceed its maximum volume, the sum of the volumes of what
/// is directly inside it. Off by default.
/// </param>
/// <param name="ProducedAt">
/// When the unit was produced, if it is known; the shelf life of its article counts from it. It is not the time the item
/// is created in the system, and it cannot be changed afterwards. Without it the item does not expire. It cannot be in
/// the future.
/// </param>
/// <param name="ProducedNow">
/// Says the unit was produced when the item is created: the production date is the instant of the creation, taken from
/// the server clock, the same as the time of the creation event. Off by default. It cannot be combined with
/// <paramref name="ProducedAt"/>, which gives another date.
/// </param>
public sealed record ItemCreateDto(
    Guid ArticleGuid,
    Guid? ParentItemContainerGuid = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false,
    DateTimeOffset? ProducedAt = null,
    bool ProducedNow = false
);
