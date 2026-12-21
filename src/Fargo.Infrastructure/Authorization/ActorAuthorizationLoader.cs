using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Authorization;

/// <summary>
/// Loads an actor's effective authorization from the store.
/// </summary>
public interface IActorAuthorizationLoader
{
    Task<ResolvedAuthorization> ResolveAsync(Guid actorGuid, ActorType actorType, CancellationToken cancellationToken = default);
}

/// <summary>
/// Loads the raw permission and partition-access records of an actor (and, for a user, of its user groups) together
/// with the partition tree, and resolves them into effective authorization with
/// <see cref="ActorAuthorizationResolver"/>.
/// </summary>
public sealed class ActorAuthorizationLoader(FargoDbContext context) : IActorAuthorizationLoader
{
    public async Task<ResolvedAuthorization> ResolveAsync(
        Guid actorGuid,
        ActorType actorType,
        CancellationToken cancellationToken = default)
    {
        var ownAccesses = await context.Set<ActorPartitionAccess>()
            .AsNoTracking()
            .Where(access => access.ActorGuid == actorGuid)
            .Select(access => new PartitionAccessRecord(access.PartitionGuid, access.AccessType, access.IsDenied))
            .ToListAsync(cancellationToken);

        var ownPermissions = await context.Set<ActorPermission>()
            .AsNoTracking()
            .Where(permission => permission.ActorGuid == actorGuid)
            .Select(permission => new ActorPermissionRecord(permission.ActionType, permission.IsDenied))
            .ToListAsync(cancellationToken);

        List<PartitionAccessRecord> groupAccesses = [];
        List<ActorPermissionRecord> groupPermissions = [];

        // Only users inherit from user groups; a service account's authorization is its own.
        if (actorType == ActorType.User)
        {
            var groupGuids = await ActiveGroupGuidsAsync(actorGuid, cancellationToken);

            if (groupGuids.Count > 0)
            {
                groupAccesses = await context.Set<UserGroupPartitionAccess>()
                    .AsNoTracking()
                    .Where(access => groupGuids.Contains(access.UserGroupGuid))
                    .Select(access => new PartitionAccessRecord(access.PartitionGuid, access.AccessType, access.IsDenied))
                    .ToListAsync(cancellationToken);

                groupPermissions = await context.Set<UserGroupPermission>()
                    .AsNoTracking()
                    .Where(permission => groupGuids.Contains(permission.UserGroupGuid))
                    .Select(permission => new ActorPermissionRecord(permission.ActionType, permission.IsDenied))
                    .ToListAsync(cancellationToken);
            }
        }

        // The resolver only needs the partitions that carry an access record and everything below them, since access
        // reaches descendants; a partition with no record ancestor is never accessible. Loading only those subtrees
        // keeps resolution cheap instead of scanning the whole partition table on every authorization.
        var recordPartitionGuids = ownAccesses.Select(a => a.PartitionGuid)
            .Concat(groupAccesses.Select(a => a.PartitionGuid))
            .Distinct()
            .ToArray();

        var partitionParents = recordPartitionGuids.Length == 0
            ? new Dictionary<Guid, Guid?>()
            : await SubtreeParentsAsync(recordPartitionGuids, cancellationToken);

        return ActorAuthorizationResolver.Resolve(
            ownAccesses, groupAccesses, partitionParents, ownPermissions, groupPermissions);
    }

    // The record partitions and all of their descendants, each with its parent, so the resolver can expand access
    // down the hierarchy and apply denies along each path.
    private async Task<IReadOnlyDictionary<Guid, Guid?>> SubtreeParentsAsync(Guid[] rootGuids, CancellationToken cancellationToken)
    {
        FormattableString query = $"""
        WITH RECURSIVE subtree AS
        (
            SELECT guid, parent_partition_guid FROM partitions WHERE guid = ANY({rootGuids})
            UNION
            SELECT child.guid, child.parent_partition_guid
            FROM partitions child
            INNER JOIN subtree parent ON child.parent_partition_guid = parent.guid
        )
        SELECT guid AS "Guid", parent_partition_guid AS "ParentPartitionGuid" FROM subtree;
        """;

        var rows = await context.Database.SqlQuery<PartitionParentRow>(query).ToListAsync(cancellationToken);

        return rows.ToDictionary(row => row.Guid, row => row.ParentPartitionGuid);
    }

    private sealed record PartitionParentRow(Guid Guid, Guid? ParentPartitionGuid);

    // The active user groups the user belongs to, plus their active ancestors.
    private async Task<List<Guid>> ActiveGroupGuidsAsync(Guid userGuid, CancellationToken cancellationToken)
    {
        FormattableString query = $"""
        WITH RECURSIVE user_group_hierarchy AS
        (
            SELECT ug.guid, ug.parent_user_group_guid
            FROM user_groups ug
            INNER JOIN user_user_groups uug ON uug.user_group_guid = ug.guid
            INNER JOIN actors a ON a.guid = uug.user_guid
            WHERE a.guid = {userGuid} AND a.is_active = true AND ug.is_active = true

            UNION ALL

            SELECT parent.guid, parent.parent_user_group_guid
            FROM user_groups parent
            INNER JOIN user_group_hierarchy child ON child.parent_user_group_guid = parent.guid
            WHERE parent.is_active = true
        )
        SELECT DISTINCT guid FROM user_group_hierarchy;
        """;

        return await context.Database.SqlQuery<Guid>(query).ToListAsync(cancellationToken);
    }
}
