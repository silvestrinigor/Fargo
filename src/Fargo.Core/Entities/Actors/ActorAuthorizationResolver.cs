namespace Fargo.Core.Entities.Actors;

/// <summary>
/// One partition access record used by the resolver: the partition, how much it grants and whether it is a deny.
/// </summary>
public readonly record struct PartitionAccessRecord(Guid PartitionGuid, PartitionAccessType AccessType, bool IsDenied);

/// <summary>
/// One permission record used by the resolver: the action and whether it is a deny.
/// </summary>
public readonly record struct ActorPermissionRecord(ActionType ActionType, bool IsDenied);

/// <summary>
/// The effective authorization of an actor after grants, denies and the partition hierarchy are resolved.
/// </summary>
public sealed record ResolvedAuthorization(
    IReadOnlySet<ActionType> Permissions,
    IReadOnlySet<Guid> ReadablePartitionGuids,
    IReadOnlySet<Guid> WritablePartitionGuids,
    IReadOnlySet<Guid> GrantedPartitionGuids);

/// <summary>
/// Resolves an actor's effective permissions and partition access from its own records and, for a user, the records
/// of its user groups.
/// </summary>
/// <remarks>
/// The rules, shared by permissions and partition access:
/// <list type="bullet">
/// <item>An explicit record on the actor itself wins over any record its groups have for the same thing.</item>
/// <item>When the actor has no record, the groups decide; among groups a deny wins over a grant.</item>
/// <item>A grant of <see cref="PartitionAccessType.ReadAndWrite"/> outranks a grant of <see cref="PartitionAccessType.Read"/>.</item>
/// </list>
/// Partition access flows down the hierarchy: access to a partition reaches its descendants. A deny on a partition
/// overrides access it would otherwise inherit from an ancestor, because the nearest record on the path from the
/// partition up to the root decides.
/// </remarks>
public static class ActorAuthorizationResolver
{
    public static ResolvedAuthorization Resolve(
        IEnumerable<PartitionAccessRecord> actorAccesses,
        IEnumerable<PartitionAccessRecord> groupAccesses,
        IReadOnlyDictionary<Guid, Guid?> partitionParents,
        IEnumerable<ActorPermissionRecord> actorPermissions,
        IEnumerable<ActorPermissionRecord> groupPermissions)
    {
        ArgumentNullException.ThrowIfNull(partitionParents);

        var permissions = ResolvePermissions(actorPermissions, groupPermissions);

        // One record per partition on the actor itself (the store enforces this), so the last one wins if repeated.
        var actorByPartition = new Dictionary<Guid, (PartitionAccessType Type, bool Denied)>();
        foreach (var record in actorAccesses)
        {
            actorByPartition[record.PartitionGuid] = (record.AccessType, record.IsDenied);
        }

        // Group records collapse to one per partition: a deny by any group wins; otherwise the strongest grant.
        var groupDenied = new HashSet<Guid>();
        var groupGrant = new Dictionary<Guid, PartitionAccessType>();
        foreach (var record in groupAccesses)
        {
            if (record.IsDenied)
            {
                groupDenied.Add(record.PartitionGuid);
            }
            else
            {
                groupGrant[record.PartitionGuid] = groupGrant.TryGetValue(record.PartitionGuid, out var type)
                    ? Max(type, record.AccessType)
                    : record.AccessType;
            }
        }

        // The effective direct record for a partition: the actor's own if any, otherwise the groups'.
        (bool Has, PartitionAccessType Type, bool Denied) Direct(Guid partitionGuid)
        {
            if (actorByPartition.TryGetValue(partitionGuid, out var own))
            {
                return (true, own.Type, own.Denied);
            }

            if (groupDenied.Contains(partitionGuid))
            {
                return (true, default, true);
            }

            if (groupGrant.TryGetValue(partitionGuid, out var granted))
            {
                return (true, granted, false);
            }

            return (false, default, false);
        }

        // Effective access for a partition: walk up from it; the nearest partition with a direct record decides.
        (bool Granted, PartitionAccessType Type) Effective(Guid partitionGuid)
        {
            var current = partitionGuid;
            var guard = 0;

            while (true)
            {
                var direct = Direct(current);

                if (direct.Has)
                {
                    return direct.Denied ? (false, default) : (true, direct.Type);
                }

                if (!partitionParents.TryGetValue(current, out var parent) || parent is not { } parentGuid)
                {
                    return (false, default);
                }

                current = parentGuid;

                if (++guard > 100_000)
                {
                    return (false, default);
                }
            }
        }

        var readable = new HashSet<Guid>();
        var writable = new HashSet<Guid>();

        foreach (var partitionGuid in partitionParents.Keys)
        {
            var (granted, type) = Effective(partitionGuid);

            if (!granted)
            {
                continue;
            }

            readable.Add(partitionGuid);

            if (type == PartitionAccessType.ReadAndWrite)
            {
                writable.Add(partitionGuid);
            }
        }

        // The partitions directly granted (not inherited), for defaulting a new entity's partitions.
        var grantedDirect = new HashSet<Guid>();
        var directPartitions = new HashSet<Guid>(actorByPartition.Keys);
        directPartitions.UnionWith(groupGrant.Keys);
        directPartitions.UnionWith(groupDenied);

        foreach (var partitionGuid in directPartitions)
        {
            var direct = Direct(partitionGuid);

            if (direct.Has && !direct.Denied)
            {
                grantedDirect.Add(partitionGuid);
            }
        }

        return new ResolvedAuthorization(permissions, readable, writable, grantedDirect);
    }

    private static IReadOnlySet<ActionType> ResolvePermissions(
        IEnumerable<ActorPermissionRecord> actorPermissions,
        IEnumerable<ActorPermissionRecord> groupPermissions)
    {
        var actorByAction = new Dictionary<ActionType, bool>();
        foreach (var record in actorPermissions)
        {
            actorByAction[record.ActionType] = record.IsDenied;
        }

        var groupDenied = new HashSet<ActionType>();
        var groupGranted = new HashSet<ActionType>();
        foreach (var record in groupPermissions)
        {
            if (record.IsDenied)
            {
                groupDenied.Add(record.ActionType);
            }
            else
            {
                groupGranted.Add(record.ActionType);
            }
        }

        var actions = new HashSet<ActionType>(actorByAction.Keys);
        actions.UnionWith(groupGranted);
        actions.UnionWith(groupDenied);

        var permissions = new HashSet<ActionType>();
        foreach (var action in actions)
        {
            bool granted;

            if (actorByAction.TryGetValue(action, out var denied))
            {
                granted = !denied;
            }
            else
            {
                granted = groupGranted.Contains(action) && !groupDenied.Contains(action);
            }

            if (granted)
            {
                permissions.Add(action);
            }
        }

        return permissions;
    }

    private static PartitionAccessType Max(PartitionAccessType a, PartitionAccessType b)
        => (PartitionAccessType)Math.Max((int)a, (int)b);
}
