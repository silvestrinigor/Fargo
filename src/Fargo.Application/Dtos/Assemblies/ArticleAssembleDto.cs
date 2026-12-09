using UnitsNet;

namespace Fargo.Application.Dtos.Assemblies;

/// <summary>
/// Builds units of the kit or pack from its components, taken from the source container; the kit is placed in the
/// destination container.
/// </summary>
/// <param name="Quantity">Units to build. A whole number for an entity-tracked kit.</param>
/// <param name="SourceContainerGuid">The container the components are taken from, directly inside it.</param>
/// <param name="DestinationContainerGuid">The container the kit is placed in.</param>
/// <param name="ComponentItemGuids">
/// Entity-tracked kits only: the component items to consume, exactly the number each component needs for the
/// quantity, all directly inside the source container. When omitted, the active items that
/// expire soonest are taken from the source container.
/// </param>
/// <param name="ProducedAt">
/// Entity-tracked kits only: when the kit items were produced. Their expiry is this instant plus the shelf life of the
/// kit article. Without it the kit items do not expire.
/// </param>
/// <param name="PartitionsToAdd">Entity-tracked kits only: the partitions of the kit items.</param>
/// <param name="EnforceMaxMass">Reject the assembly when the destination would exceed its maximum mass. Off by default.</param>
/// <param name="EnforceMaxVolume">Reject the assembly when the destination would exceed its maximum volume. Off by default.</param>
public sealed record ArticleAssembleDto(
    Scalar Quantity,
    Guid SourceContainerGuid,
    Guid DestinationContainerGuid,
    IReadOnlyCollection<Guid>? ComponentItemGuids = null,
    DateTimeOffset? ProducedAt = null,
    IReadOnlyCollection<Guid>? PartitionsToAdd = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);

/// <summary>
/// Takes units of the kit or pack apart, from the source container; the components are restored in the destination
/// container.
/// </summary>
/// <param name="Quantity">Units to take apart. A whole number for an entity-tracked kit.</param>
/// <param name="SourceContainerGuid">The container the kit is taken from, directly inside it.</param>
/// <param name="DestinationContainerGuid">The container the components are restored in.</param>
/// <param name="KitItemGuids">
/// Entity-tracked kits only: the kit items to take apart, exactly the quantity of them, all directly
/// inside the source container. When omitted, the active kit items that expire soonest are taken.
/// </param>
/// <param name="EnforceMaxMass">Reject the disassembly when the destination would exceed its maximum mass. Off by default.</param>
/// <param name="EnforceMaxVolume">Reject the disassembly when the destination would exceed its maximum volume. Off by default.</param>
public sealed record ArticleDisassembleDto(
    Scalar Quantity,
    Guid SourceContainerGuid,
    Guid DestinationContainerGuid,
    IReadOnlyCollection<Guid>? KitItemGuids = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
);
