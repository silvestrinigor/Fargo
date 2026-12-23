using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;

namespace Fargo.Core.Entities;

/// <summary>
/// Base of every first-class entity.
/// </summary>
/// <remarks>
/// Every entity has one row in the shared <c>entities</c> table, keyed by <see cref="Guid"/> and
/// tagged with its <see cref="EntityType"/>. Derived tables (EF Core Table-Per-Type) reference it
/// through a foreign key on <c>entities.guid</c>. Append-only records such as audit logs and item
/// events are deliberately not entities and have no row there.
///
/// The name, the description and the partition membership shared by every kind live here, on the
/// base, and are stored on the <c>entities</c> row and in the shared <c>entity_partitions</c> table.
/// </remarks>
public abstract class Entity : IPartitionedGuidsReadOnly
{
    /// <summary>
    /// Derived types may assign a well-known identifier (e.g. the global partition or the built-in
    /// administrator) instead of the generated one.
    /// </summary>
    public Guid Guid { get; protected init; } = Guid.NewGuid();

    public EntityType EntityType { get; protected init; }

    /// <summary>
    /// The entity's name. <see langword="null"/> only for kinds that allow it (an item may have none).
    /// For actors and user groups it holds the nameid and is validated as one; see the derived type.
    /// </summary>
    public Name? Name { get; set; }

    public Description Description { get; set; } = Description.Empty;

    /// <summary>
    /// Partitions the entity is directly placed in (membership), not the partitions an actor may access.
    /// Membership of descendant partitions is inherited through the hierarchy and is not represented here.
    /// </summary>
    public IReadOnlyCollection<EntityPartition> Partitions => partitions;

    public IReadOnlyCollection<Guid> PartitionGuids => [.. partitions.Select(p => p.PartitionGuid)];

    private readonly List<EntityPartition> partitions = [];

    /// <summary>
    /// Places the entity in the partition. Idempotent: does nothing if it is already a member.
    /// </summary>
    /// <exception cref="Common.FargoCoreException">A kind-specific rule forbids the change.</exception>
    /// <exception cref="Exceptions.Entities.EntityPartitionLimitExceededFargoCoreException">
    /// Adding would exceed <see cref="Common.RelationLimits.MaxPartitionMemberships"/>.
    /// </exception>
    public void AddPartition(Partition partition)
    {
        ArgumentNullException.ThrowIfNull(partition);

        ValidateAddPartition(partition);

        if (partitions.Any(p => p.PartitionGuid == partition.Guid))
        {
            return;
        }

        ThrowIfPartitionLimitReached();

        partitions.Add(new EntityPartition(this, partition));
    }

    // Avoids loading the partition when only a well-known identifier (for example the global partition) is needed.
    internal void AddPartition(Guid partitionGuid)
    {
        if (partitionGuid == Guid.Empty)
        {
            throw new ArgumentException("Partition GUID cannot be empty.", nameof(partitionGuid));
        }

        if (partitions.Any(p => p.PartitionGuid == partitionGuid))
        {
            return;
        }

        ThrowIfPartitionLimitReached();

        partitions.Add(new EntityPartition(this, partitionGuid));
    }

    /// <summary>
    /// Removes the entity from the partition. Does nothing if it is not a member.
    /// </summary>
    /// <exception cref="Common.FargoCoreException">A kind-specific rule forbids the change.</exception>
    public void RemovePartition(Guid partitionGuid)
    {
        ValidateRemovePartition(partitionGuid);

        partitions.RemoveAll(p => p.PartitionGuid == partitionGuid);
    }

    /// <summary>
    /// A kind-specific guard run before a partition is added. The base allows everything.
    /// </summary>
    protected virtual void ValidateAddPartition(Partition partition)
    {
    }

    private void ThrowIfPartitionLimitReached()
    {
        if (partitions.Count >= Common.RelationLimits.MaxPartitionMemberships)
        {
            throw new Exceptions.Entities.EntityPartitionLimitExceededFargoCoreException(
                Common.RelationLimits.MaxPartitionMemberships);
        }
    }

    /// <summary>
    /// A kind-specific guard run before a partition is removed. The base allows everything.
    /// </summary>
    protected virtual void ValidateRemovePartition(Guid partitionGuid)
    {
    }
}
