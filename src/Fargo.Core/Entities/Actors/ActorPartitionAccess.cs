using Fargo.Core.Entities.Partitions;

namespace Fargo.Core.Entities.Actors;

/// <summary>
/// A partition access record of an actor: the partition, how much it grants (<see cref="AccessType"/>) and whether
/// it is a grant or an explicit deny (<see cref="IsDenied"/>). Access to descendant partitions is inherited through
/// the partition hierarchy; a deny on a partition overrides any access inherited from an ancestor.
/// </summary>
public class ActorPartitionAccess
{
    public Guid ActorGuid { get; private init; }

    public Actor Actor { get; private init; }

    public Guid PartitionGuid { get; private init; }

    public Partition Partition { get; private init; }

    public PartitionAccessType AccessType { get; private set; }

    /// <summary>
    /// <see langword="true"/> when this record denies the access rather than granting it.
    /// </summary>
    public bool IsDenied { get; private set; }

    // Required by EF Core.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor.
    private ActorPartitionAccess()
#pragma warning restore CS8618
    {
    }

    internal ActorPartitionAccess(Actor actor, Partition partition, PartitionAccessType accessType, bool isDenied)
    {
        ArgumentNullException.ThrowIfNull(actor);

        ArgumentNullException.ThrowIfNull(partition);

        Actor = actor;
        ActorGuid = actor.Guid;

        Partition = partition;
        PartitionGuid = partition.Guid;

        AccessType = accessType;
        IsDenied = isDenied;
    }

    // Avoids loading the partition when only a well-known identifier (e.g. global) is needed.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor.
    internal ActorPartitionAccess(Actor actor, Guid partitionGuid, PartitionAccessType accessType, bool isDenied)
#pragma warning restore CS8618
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (partitionGuid == Guid.Empty)
        {
            throw new ArgumentException(
                "Partition GUID cannot be empty.",
                nameof(partitionGuid));
        }

        Actor = actor;
        ActorGuid = actor.Guid;

        PartitionGuid = partitionGuid;

        AccessType = accessType;
        IsDenied = isDenied;
    }

    internal void Set(PartitionAccessType accessType, bool isDenied)
    {
        AccessType = accessType;
        IsDenied = isDenied;
    }
}
