namespace Fargo.Core.Entities.Partitions;

/// <summary>
/// A partition an entity is directly placed in; it contributes to the entity's partition scope. One row per
/// (entity, partition) pair in the shared <c>entity_partitions</c> table, so every kind of entity shares the
/// same membership mechanism.
/// </summary>
/// <remarks>
/// Membership of descendant partitions is inherited through the partition hierarchy and is not represented here.
/// </remarks>
public class EntityPartition
{
    public Guid EntityGuid { get; private init; }

    public Entity Entity { get; private init; }

    public Guid PartitionGuid { get; private init; }

    public Partition Partition { get; private init; }

    // Required by EF Core.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor.
    private EntityPartition() { }
#pragma warning restore CS8618

    internal EntityPartition(Entity entity, Partition partition)
    {
        ArgumentNullException.ThrowIfNull(entity);

        ArgumentNullException.ThrowIfNull(partition);

        Entity = entity;
        EntityGuid = entity.Guid;

        Partition = partition;
        PartitionGuid = partition.Guid;
    }

    // Avoids loading the partition when only a well-known identifier (for example the global partition) is needed.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor.
    internal EntityPartition(Entity entity, Guid partitionGuid)
#pragma warning restore CS8618
    {
        ArgumentNullException.ThrowIfNull(entity);

        if (partitionGuid == Guid.Empty)
        {
            throw new ArgumentException("Partition GUID cannot be empty.", nameof(partitionGuid));
        }

        Entity = entity;
        EntityGuid = entity.Guid;

        PartitionGuid = partitionGuid;
    }
}
