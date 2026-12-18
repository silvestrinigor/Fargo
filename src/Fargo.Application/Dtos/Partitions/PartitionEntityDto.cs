using Fargo.Core.Entities;

namespace Fargo.Application.Dtos.Partitions;

/// <summary>
/// One entity placed in a partition. It identifies the entity and its kind only; read the details from the endpoint of
/// that kind, filtering by <see cref="Guid"/>. A user and a service account are both an <see cref="EntityType.Actor"/>.
/// </summary>
public sealed record PartitionEntityDto(
    Guid Guid,
    EntityType EntityType
);
