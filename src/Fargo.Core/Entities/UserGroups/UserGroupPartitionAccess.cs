using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;

namespace Fargo.Core.Entities.UserGroups;

/// <summary>
/// A partition access record for the members of a user group: the partition, how much it grants
/// (<see cref="AccessType"/>) and whether it is a grant or an explicit deny (<see cref="IsDenied"/>). Access to
/// descendant partitions is inherited through the hierarchy. A member's own record for a partition overrides the
/// group's.
/// </summary>
public class UserGroupPartitionAccess
{
    public Guid UserGroupGuid { get; private init; }

    public UserGroup UserGroup { get; private init; }

    public Guid PartitionGuid { get; private init; }

    public Partition Partition { get; private init; }

    public PartitionAccessType AccessType { get; private set; }

    public bool IsDenied { get; private set; }

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor.
    private UserGroupPartitionAccess() { }
#pragma warning restore CS8618

    internal UserGroupPartitionAccess(UserGroup userGroup, Partition partition, PartitionAccessType accessType, bool isDenied)
    {
        ArgumentNullException.ThrowIfNull(userGroup);

        ArgumentNullException.ThrowIfNull(partition);

        UserGroup = userGroup;
        UserGroupGuid = userGroup.Guid;

        Partition = partition;
        PartitionGuid = partition.Guid;

        AccessType = accessType;
        IsDenied = isDenied;
    }

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor.
    internal UserGroupPartitionAccess(UserGroup userGroup, Guid partitionGuid, PartitionAccessType accessType, bool isDenied)
#pragma warning restore CS8618
    {
        ArgumentNullException.ThrowIfNull(userGroup);

        if (partitionGuid == Guid.Empty)
        {
            throw new ArgumentException(
                "Partition GUID cannot be empty.",
                nameof(partitionGuid));
        }

        UserGroup = userGroup;
        UserGroupGuid = userGroup.Guid;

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
