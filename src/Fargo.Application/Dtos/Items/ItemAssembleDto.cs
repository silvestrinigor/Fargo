namespace Fargo.Application.Dtos.Items;

/// <summary>
/// Builds one kit or pack item. For a normal entity-tracked kit or pack, give the component items in
/// <see cref="ComponentItemGuids"/>; they must all sit directly inside one container, and the kit item is created in
/// that same container. For a cross-mode pack (an entity-tracked pack of an event-tracked source) leave the component
/// items empty and give <see cref="ContainerGuid"/> instead: the pack's worth of source stock is consumed from that
/// container and one pack item is produced there.
/// </summary>
/// <param name="KitArticleGuid">The entity-tracked kit or pack article to build.</param>
/// <param name="ComponentItemGuids">
/// The component items to consume, exactly the set the kit definition requires: for each component article, as many
/// items as the kit needs, with no duplicates and nothing extra. All must be active and directly inside one container.
/// Leave empty for a cross-mode pack.
/// </param>
/// <param name="ContainerGuid">
/// The container holding the event-tracked source stock, where the new pack item is placed. Required for a cross-mode
/// pack and ignored otherwise.
/// </param>
/// <param name="RestoreItemGuid">
/// For a cross-mode pack, a consumed pack item of this article to restore instead of creating a new one. Leave
/// <see langword="null"/> to create a new pack item.
/// </param>
/// <param name="ProducedAt">
/// When the kit item was produced. Its expiry is this instant plus the shelf life of the kit article. Without it the
/// kit item does not expire. Ignored when a pack item is restored.
/// </param>
/// <param name="PartitionsToAdd">The partitions of the new kit item.</param>
/// <param name="EnforceMaxMass">Reject the assembly when the container would exceed its maximum mass. Off by default.</param>
/// <param name="EnforceMaxVolume">Reject the assembly when the container would exceed its maximum volume. Off by default.</param>
public sealed record ItemAssembleDto(
    Guid KitArticleGuid,
    IReadOnlyCollection<Guid>? ComponentItemGuids = null,
    Guid? ContainerGuid = null,
    Guid? RestoreItemGuid = null,
    DateTimeOffset? ProducedAt = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);
