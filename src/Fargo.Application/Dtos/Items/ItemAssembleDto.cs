namespace Fargo.Application.Dtos.Items;

/// <summary>
/// Builds one kit or pack item from its component items. The components must all sit directly inside one container, and
/// the kit item is created in that same container.
/// </summary>
/// <param name="KitArticleGuid">The entity-tracked kit or pack article to build.</param>
/// <param name="ComponentItemGuids">
/// The component items to consume, exactly the set the kit definition requires: for each component article, as many
/// items as the kit needs, with no duplicates and nothing extra. All must be active and directly inside one container.
/// </param>
/// <param name="ProducedAt">
/// When the kit item was produced. Its expiry is this instant plus the shelf life of the kit article. Without it the
/// kit item does not expire.
/// </param>
/// <param name="PartitionsToAdd">The partitions of the new kit item.</param>
/// <param name="EnforceMaxMass">Reject the assembly when the container would exceed its maximum mass. Off by default.</param>
/// <param name="EnforceMaxVolume">Reject the assembly when the container would exceed its maximum volume. Off by default.</param>
public sealed record ItemAssembleDto(
    Guid KitArticleGuid,
    IReadOnlyCollection<Guid> ComponentItemGuids,
    DateTimeOffset? ProducedAt = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);
