using Fargo.Application.Dtos.Users;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.UserGroups;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class UserResolvedAuthorizationQueryRepository(FargoDbContext context)
    : IUserResolvedAuthorizationQueryRepository
{
    public async Task<UserResolvedAuthorizationDto?> GetAsync(
        Guid userGuid,
        IReadOnlyCollection<Guid> visiblePartitionGuids,
        CancellationToken cancellationToken = default)
    {
        var actor = await context.Actors.AsNoTracking()
            .Where(x => x.Guid == userGuid && x.ActorType == ActorType.User)
            .Select(x => new { x.Guid, x.IsActive })
            .SingleOrDefaultAsync(cancellationToken);

        if (actor is null)
        {
            return null;
        }

        var ownPermissions = await context.Set<ActorPermission>().AsNoTracking()
            .Where(x => x.ActorGuid == userGuid)
            .Select(x => new PermissionRecord(x.ActionType, x.IsDenied, null))
            .ToListAsync(cancellationToken);

        var ownAccesses = await context.Set<ActorPartitionAccess>().AsNoTracking()
            .Where(x => x.ActorGuid == userGuid)
            .Select(x => new AccessRecord(x.PartitionGuid, x.AccessType, x.IsDenied, null))
            .ToListAsync(cancellationToken);

        List<PermissionRecord> groupPermissions = [];
        List<AccessRecord> groupAccesses = [];

        if (actor.IsActive)
        {
            var groupGuids = await ActiveGroupGuidsAsync(userGuid, cancellationToken);
            if (groupGuids.Count > 0)
            {
                groupPermissions = await context.Set<UserGroupPermission>().AsNoTracking()
                    .Where(x => groupGuids.Contains(x.UserGroupGuid))
                    .Select(x => new PermissionRecord(x.ActionType, x.IsDenied, x.UserGroupGuid))
                    .ToListAsync(cancellationToken);

                groupAccesses = await context.Set<UserGroupPartitionAccess>().AsNoTracking()
                    .Where(x => groupGuids.Contains(x.UserGroupGuid))
                    .Select(x => new AccessRecord(x.PartitionGuid, x.AccessType, x.IsDenied, x.UserGroupGuid))
                    .ToListAsync(cancellationToken);
            }
        }

        var permissions = ResolvePermissions(ownPermissions, groupPermissions, actor.IsActive);
        var visible = visiblePartitionGuids.Distinct().ToArray();
        var parents = visible.Length == 0
            ? new Dictionary<Guid, Guid?>()
            : await VisiblePartitionsAndAncestorsAsync(visible, cancellationToken);
        var accesses = ResolveAccesses(visible, parents, ownAccesses, groupAccesses, actor.IsActive);

        return new UserResolvedAuthorizationDto(actor.Guid, actor.IsActive, permissions, accesses);
    }

    private static IReadOnlyCollection<ResolvedPermissionDto> ResolvePermissions(
        IReadOnlyCollection<PermissionRecord> own,
        IReadOnlyCollection<PermissionRecord> groups,
        bool isActive)
    {
        var ownByAction = own.ToDictionary(x => x.ActionType);
        var groupByAction = groups.GroupBy(x => x.ActionType).ToDictionary(x => x.Key, x => x.ToList());
        var result = new List<ResolvedPermissionDto>();

        foreach (var action in Enum.GetValues<ActionType>())
        {
            ownByAction.TryGetValue(action, out var direct);
            groupByAction.TryGetValue(action, out var inherited);
            inherited ??= [];

            var directState = State(direct);
            var effective = AuthorizationState.Undefined;
            var implicitGrant = false;
            var sources = new List<AuthorizationSourceDto>();

            if (direct is not null)
            {
                effective = isActive ? State(direct) : AuthorizationState.Undefined;
                sources.Add(Source(direct, determines: isActive));
                sources.AddRange(inherited.Select(x => Source(x, determines: false)));
            }
            else if (isActive && inherited.Count > 0)
            {
                var winningDenied = inherited.Any(x => x.IsDenied);
                effective = winningDenied ? AuthorizationState.Denied : AuthorizationState.Granted;
                implicitGrant = true;
                sources.AddRange(inherited.Select(x => Source(x, x.IsDenied == winningDenied)));
            }

            result.Add(new ResolvedPermissionDto(action, directState, effective, implicitGrant, sources));
        }

        return result;
    }

    private static IReadOnlyCollection<ResolvedPartitionAccessDto> ResolveAccesses(
        IReadOnlyCollection<Guid> visible,
        IReadOnlyDictionary<Guid, Guid?> parents,
        IReadOnlyCollection<AccessRecord> own,
        IReadOnlyCollection<AccessRecord> groups,
        bool isActive)
    {
        var visibleSet = visible.ToHashSet();
        var ownByPartition = own.ToDictionary(x => x.PartitionGuid);
        var groupByPartition = groups.GroupBy(x => x.PartitionGuid).ToDictionary(x => x.Key, x => x.ToList());
        var result = new List<ResolvedPartitionAccessDto>();

        foreach (var partitionGuid in visible.Order())
        {
            ownByPartition.TryGetValue(partitionGuid, out var direct);
            var directState = State(direct);
            PartitionAccessType? directType = direct is { IsDenied: false } ? direct.AccessType : null;

            var effective = AuthorizationState.Undefined;
            PartitionAccessType? effectiveType = null;
            var implicitGrant = false;
            var inheritedFromParent = false;
            Guid? resolvedFrom = null;
            var sources = new List<AuthorizationSourceDto>();

            if (isActive)
            {
                var current = partitionGuid;
                var guard = 0;
                while (true)
                {
                    ownByPartition.TryGetValue(current, out var ownRecord);
                    groupByPartition.TryGetValue(current, out var groupRecords);
                    groupRecords ??= [];

                    if (ownRecord is not null)
                    {
                        effective = State(ownRecord);
                        effectiveType = ownRecord.IsDenied ? null : ownRecord.AccessType;
                        resolvedFrom = visibleSet.Contains(current) ? current : null;
                        inheritedFromParent = current != partitionGuid;
                        sources.Add(Source(ownRecord, true, visibleSet.Contains(current) ? current : null));
                        sources.AddRange(groupRecords.Select(x => Source(x, false, visibleSet.Contains(current) ? current : null)));
                        break;
                    }

                    if (groupRecords.Count > 0)
                    {
                        var denied = groupRecords.Any(x => x.IsDenied);
                        effective = denied ? AuthorizationState.Denied : AuthorizationState.Granted;
                        effectiveType = denied
                            ? null
                            : groupRecords.Max(x => x.AccessType);
                        implicitGrant = true;
                        resolvedFrom = visibleSet.Contains(current) ? current : null;
                        inheritedFromParent = current != partitionGuid;
                        sources.AddRange(groupRecords.Select(x => Source(
                            x,
                            x.IsDenied == denied && (denied || x.AccessType == effectiveType),
                            visibleSet.Contains(current) ? current : null)));
                        break;
                    }

                    if (!parents.TryGetValue(current, out var parent) || parent is null || ++guard > 100_000)
                    {
                        break;
                    }
                    current = parent.Value;
                }
            }

            result.Add(new ResolvedPartitionAccessDto(
                partitionGuid, directState, directType, effective, effectiveType, implicitGrant,
                inheritedFromParent, resolvedFrom, sources));
        }

        return result;
    }

    private async Task<Dictionary<Guid, Guid?>> VisiblePartitionsAndAncestorsAsync(
        Guid[] visible,
        CancellationToken cancellationToken)
    {
        FormattableString query = $"""
        WITH RECURSIVE ancestors AS
        (
            SELECT guid, parent_partition_guid FROM partitions WHERE guid = ANY({visible})
            UNION
            SELECT parent.guid, parent.parent_partition_guid
            FROM partitions parent
            INNER JOIN ancestors child ON parent.guid = child.parent_partition_guid
        )
        SELECT DISTINCT guid, parent_partition_guid FROM ancestors;
        """;

        var rows = await context.Database.SqlQuery<PartitionParentRow>(query).ToListAsync(cancellationToken);
        return rows.ToDictionary(x => x.Guid, x => x.ParentPartitionGuid);
    }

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

    private static AuthorizationState State(PermissionRecord? record)
        => record is null ? AuthorizationState.Undefined : record.IsDenied ? AuthorizationState.Denied : AuthorizationState.Granted;

    private static AuthorizationState State(AccessRecord? record)
        => record is null ? AuthorizationState.Undefined : record.IsDenied ? AuthorizationState.Denied : AuthorizationState.Granted;

    private static AuthorizationSourceDto Source(PermissionRecord record, bool determines)
        => new(record.UserGroupGuid, State(record), DeterminesEffectiveState: determines);

    private static AuthorizationSourceDto Source(AccessRecord record, bool determines, Guid? partitionGuid)
        => new(record.UserGroupGuid, State(record), record.AccessType, partitionGuid, determines);

    private sealed record PermissionRecord(ActionType ActionType, bool IsDenied, Guid? UserGroupGuid);
    private sealed record AccessRecord(Guid PartitionGuid, PartitionAccessType AccessType, bool IsDenied, Guid? UserGroupGuid);
    private sealed record PartitionParentRow(Guid Guid, Guid? ParentPartitionGuid);
}
