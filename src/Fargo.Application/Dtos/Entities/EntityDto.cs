using Fargo.Core.Entities;
using Fargo.Core.Informations;

namespace Fargo.Application.Dtos.Entities;

/// <summary>
/// The kind-independent information every entity shares: its identifier and kind, its optional name, its
/// description and the partitions it is placed in. Read the kind-specific details from the endpoint of that kind.
/// </summary>
public sealed record EntityDto(
    Guid Guid,
    EntityType EntityType,
    Name? Name,
    Description Description,
    IReadOnlyCollection<Guid> PartitionGuids
);
