using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.UserGroups;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Informations;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class UserGroupRepository(FargoDbContext context) : IUserGroupRepository, IUserGroupQueryRepository
{
    private readonly DbSet<UserGroup> userGroups = context.UserGroups;

    public Task<bool> AnyAsync(CancellationToken cancellationToken = default)
        => userGroups.AnyAsync(cancellationToken);

    public void Add(UserGroup userGroup) => userGroups.Add(userGroup);

    public void Remove(UserGroup userGroup) => userGroups.Remove(userGroup);

    // Single global key: a cycle can span groups whose only shared node is along their paths, so a per-group
    // key cannot reliably serialize the conflicting re-parents. Cheap in practice, because the caller takes
    // the lock only when assigning a parent group.
    private const long HierarchyLockKey = 0x_7A60_C017_A10C_3703;

    public async Task AcquireHierarchyLockAsync(CancellationToken cancellationToken = default)
    {
        // Transaction-scoped advisory lock: released when the surrounding transaction ends, so it must run
        // inside one (the user-group-update command runs under the transactional unit-of-work
        // decorator); otherwise it would release after this statement.
        FormattableString query = $"SELECT pg_advisory_xact_lock({HierarchyLockKey})";

        await context.Database.ExecuteSqlInterpolatedAsync(query, cancellationToken);
    }

    public Task<UserGroup?> GetByGuidAsync(Guid entityGuid, CancellationToken cancellationToken = default)
    {
        return userGroups
        .Include(userGroup => userGroup.PermissionGrants)
        .Include(userGroup => userGroup.Partitions)
        .Include(userGroup => userGroup.PartitionAccesses)
        .AsSplitQuery()
        .SingleOrDefaultAsync(userGroup => userGroup.Guid == entityGuid, cancellationToken);
    }

    public Task<bool> ExistsByNameidAsync(Nameid nameid, CancellationToken cancellationToken = default)
    {
        var value = nameid.Value.ToLower();

        return userGroups.AnyAsync(userGroup => userGroup.Name != null && ((string)userGroup.Name).ToLower() == value, cancellationToken);
    }

    public async Task<UserGroupDto?> GetInfoByGuidAsync(
        Guid entityGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        var userGroup = await ApplyPartitionFilter(
                userGroups
                    .AsNoTracking(),
                childOfAnyOfThesePartitions)
            .Where(userGroup => userGroup.Guid == entityGuid)
            .AsSplitQuery()
            .Select(UserGroupDtoMappings.Projection)
            .SingleOrDefaultAsync(cancellationToken);

        return userGroup;
    }

    private static readonly Sort DefaultSort = new("nameid", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<UserGroup, object?>>> UserGroupSortFields =
        new Dictionary<string, Expression<Func<UserGroup, object?>>>
        {
            ["guid"] = g => g.Guid,
            ["nameid"] = g => g.Name,
            ["description"] = g => g.Description,
            ["isactive"] = g => g.IsActive,
        };

    public async Task<PagedResult<UserGroupSummaryDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Sort? sort = null,
        string? search = null,
        IReadOnlyCollection<Guid>? guids = null,
        Guid? parentUserGroupGuid = null,
        bool? rootsOnly = null,
        bool? withoutVisibleParentGroup = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
                userGroups
                    .AsNoTracking(),
                childOfAnyOfThesePartitions);

        queryFiltered = ApplySearch(queryFiltered, search);

        // The API binds a missing guids parameter to an empty array, so empty means "no filter".
        if (guids is { Count: > 0 })
        {
            queryFiltered = queryFiltered.Where(g => guids.Contains(g.Guid));
        }

        // A named parent wins over the roots-only flag.
        if (parentUserGroupGuid is { } parent)
        {
            queryFiltered = queryFiltered.Where(g => g.ParentUserGroupGuid == parent);
        }
        else if (rootsOnly == true)
        {
            queryFiltered = queryFiltered.Where(g => g.ParentUserGroupGuid == null);
        }

        // Groups whose parent exists but is not one the actor can see (an access-orphan): shown at the top of the
        // tree next to the true roots. The accessible set is the same partition filter applied to the parent.
        if (withoutVisibleParentGroup == true)
        {
            var accessible = ApplyPartitionFilter(userGroups.AsNoTracking(), childOfAnyOfThesePartitions)
                .Select(g => g.Guid);

            queryFiltered = queryFiltered.Where(g =>
                g.ParentUserGroupGuid != null && !accessible.Contains(g.ParentUserGroupGuid.Value));
        }

        var totalCount = await queryFiltered.CountAsync(cancellationToken);

        var result = await queryFiltered
            .ApplySort(sort, UserGroupSortFields, DefaultSort, g => g.Guid)
            .WithPagination(pagination)
            .Select(UserGroupSummaryDtoMappings.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<UserGroupSummaryDto>(
            result,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    internal static IQueryable<UserGroup> ApplySearch(IQueryable<UserGroup> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return query;
        }

        var term = search.Trim();
        var pattern = $"%{SearchPattern.Escape(term)}%";
        var isGuid = Guid.TryParse(term, out var guid);

        return query.Where(g =>
            EF.Functions.ILike((string)g.Name, pattern, SearchPattern.EscapeChar)
            || EF.Functions.ILike((string)g.Description, pattern, SearchPattern.EscapeChar)
            || (isGuid && g.Guid == guid));
    }

    internal static IQueryable<UserGroup> ApplyPartitionFilter(
        IQueryable<UserGroup> query,
        IReadOnlyCollection<Guid>? partitionGuids)
        => query.WherePartitionAccessible(
            partitionGuids,
            userGroup => userGroup.Partitions,
            partition => partition.PartitionGuid);

    public async Task<IReadOnlyCollection<ActionType>> GetInheritedPermissionsAsync(
        Guid userGroupGuid, CancellationToken cancellationToken = default)
    {
        // UNION (not UNION ALL) drops repeated rows, so the walk ends even if the data ever held a cycle.
        FormattableString query = $"""
        WITH RECURSIVE user_group_chain AS
        (
            SELECT guid, parent_user_group_guid
            FROM user_groups
            WHERE guid = {userGroupGuid}

            UNION

            SELECT parent.guid, parent.parent_user_group_guid
            FROM user_groups AS parent
            INNER JOIN user_group_chain AS child
                ON child.parent_user_group_guid = parent.guid
        )
        SELECT DISTINCT permission.action_type AS permission
        FROM user_group_chain
        INNER JOIN user_group_permissions AS permission
            ON permission.user_group_guid = user_group_chain.guid
        ORDER BY permission;
        """;

        return await context.Database
            .SqlQuery<ActionType>(query)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetDescendantUserGroupGuidsAsync(Guid userGroupGuid, bool includeRoot = true, CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        WITH RECURSIVE user_group_tree AS
        (
            SELECT guid, parent_user_group_guid
            FROM user_groups
            WHERE guid = {userGroupGuid}

            UNION ALL

            SELECT child.guid, child.parent_user_group_guid
            FROM user_groups AS child
            INNER JOIN user_group_tree AS parent
                ON child.parent_user_group_guid = parent.guid
        )
        SELECT guid
        FROM user_group_tree
        """;

        var guids = await context.Database
            .SqlQuery<Guid>(query)
            .ToListAsync(cancellationToken);

        if (!includeRoot)
        {
            guids.RemoveAll(guid => guid == userGroupGuid);
        }

        return guids;
    }

    public Task<bool> HasChildrenUserGroupAsync(Guid parentUserGroupGuid, CancellationToken cancellationToken = default)
    {
        return context.UserGroups.AnyAsync(u => u.ParentUserGroupGuid == parentUserGroupGuid, cancellationToken);
    }
}
