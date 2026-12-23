using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Identity;
using Fargo.Application.Dtos.Users;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Actors.Users;
using Fargo.Core.Informations;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(FargoDbContext context) : IUserRepository, IUserQueryRepository
{
    private readonly DbSet<User> users = context.Set<User>();
    private readonly DbSet<Actor> actors = context.Actors;

    public Task<bool> AnyAsync(CancellationToken cancellationToken = default)
        => users.AnyAsync(cancellationToken);

    public void Add(User user) => actors.Add(user.Actor);

    public void Remove(User user) => actors.Remove(user.Actor);

    public Task<User?> GetByGuidAsync(Guid userGuid, CancellationToken cancellationToken = default)
        => IncludeAggregate(users)
            .SingleOrDefaultAsync(user => user.ActorGuid == userGuid, cancellationToken);

    public Task<User?> GetByNameidAsync(Nameid nameid, CancellationToken cancellationToken = default)
    {
        var value = nameid.Value.ToLower();

        return IncludeAggregate(users)
            .SingleOrDefaultAsync(user => user.Actor.Name != null && ((string)user.Actor.Name).ToLower() == value, cancellationToken);
    }

    public Task<bool> ExistsByNameidAsync(Nameid nameid, CancellationToken cancellationToken = default)
    {
        var value = nameid.Value.ToLower();

        return users.AnyAsync(user => user.Actor.Name != null && ((string)user.Actor.Name).ToLower() == value, cancellationToken);
    }

    public async Task<UserDto?> GetInfoByGuidAsync(
        Guid entityGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        var user = await ApplyPartitionFilter(
                users
                    .AsNoTracking(),
                childOfAnyOfThesePartitions)
            .Where(user => user.ActorGuid == entityGuid)
            .AsSplitQuery()
            .Select(UserDtoMappings.Projection)
            .SingleOrDefaultAsync(cancellationToken);

        return user;
    }

    public Task<IdentityMeDto?> GetIdentityAsync(Guid userGuid, CancellationToken cancellationToken = default)
        => users
            .AsNoTracking()
            .Where(user => user.ActorGuid == userGuid)
            .Select(IdentityMeDtoMappings.Projection)
            .SingleOrDefaultAsync(cancellationToken);

    private static readonly Sort DefaultSort = new("nameid", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<User, object?>>> UserSortFields =
        new Dictionary<string, Expression<Func<User, object?>>>
        {
            ["guid"] = u => u.ActorGuid,
            ["nameid"] = u => u.Actor.Name,
            ["firstname"] = u => u.FirstName,
            ["lastname"] = u => u.LastName,
            ["isactive"] = u => u.Actor.IsActive,
        };

    public async Task<PagedResult<UserSummaryDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Sort? sort = null,
        string? search = null,
        IReadOnlyCollection<Guid>? guids = null,
        IReadOnlyCollection<Guid>? userGroupGuids = null,
        bool? ungrouped = null,
        bool? withoutVisibleGroup = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
                users
                    .AsNoTracking(),
                childOfAnyOfThesePartitions);

        queryFiltered = ApplySearch(queryFiltered, search);

        // The API binds a missing guids parameter to an empty array, so empty means "no filter".
        if (guids is { Count: > 0 })
        {
            queryFiltered = queryFiltered.Where(u => guids.Contains(u.ActorGuid));
        }

        // Members of any of the given groups.
        if (userGroupGuids is { Count: > 0 })
        {
            queryFiltered = queryFiltered.Where(u =>
                u.UserGroupMemberships.Any(m => userGroupGuids.Contains(m.UserGroupGuid)));
        }

        // Users in no group at all.
        if (ungrouped == true)
        {
            queryFiltered = queryFiltered.Where(u => u.UserGroupMemberships.Count == 0);
        }

        // Users who belong to groups but to none the actor can see: the "in groups you can't see" root bucket.
        if (withoutVisibleGroup == true)
        {
            var accessibleGroups = UserGroupRepository
                .ApplyPartitionFilter(context.UserGroups.AsNoTracking(), childOfAnyOfThesePartitions)
                .Select(g => g.Guid);

            queryFiltered = queryFiltered.Where(u =>
                u.UserGroupMemberships.Count > 0
                && !u.UserGroupMemberships.Any(m => accessibleGroups.Contains(m.UserGroupGuid)));
        }

        var totalCount = await queryFiltered.CountAsync(cancellationToken);

        var result = await queryFiltered
            .ApplySort(sort, UserSortFields, DefaultSort, u => u.ActorGuid)
            .WithPagination(pagination)
            .Select(UserSummaryDtoMappings.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<UserSummaryDto>(
            result,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    internal static IQueryable<User> ApplySearch(IQueryable<User> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return query;
        }

        var term = search.Trim();
        var pattern = $"%{SearchPattern.Escape(term)}%";
        var isGuid = Guid.TryParse(term, out var guid);

        return query.Where(u =>
            EF.Functions.ILike((string)u.Actor.Name, pattern, SearchPattern.EscapeChar)
            || (isGuid && u.ActorGuid == guid));
    }

    private static IQueryable<User> IncludeAggregate(IQueryable<User> query)
        => query
        .Include(user => user.UserGroupMemberships)
        .Include(user => user.Actor).ThenInclude(actor => actor.PermissionGrants)
        .Include(user => user.Actor).ThenInclude(actor => actor.PartitionAccesses)
        .Include(user => user.Actor).ThenInclude(actor => actor.Partitions)
        .Include(user => user.Authentication)
        .AsSplitQuery();

    internal static IQueryable<User> ApplyPartitionFilter(
        IQueryable<User> query,
        IReadOnlyCollection<Guid>? partitionGuids)
        => query.WherePartitionAccessible(
            partitionGuids,
            user => user.Actor.Partitions,
            partition => partition.PartitionGuid);

    public async Task<IReadOnlyCollection<Guid>> GetGrantedPartitionAccessGuidsFromUserAsync(
        Guid userGuid,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        WITH RECURSIVE user_group_hierarchy AS
        (
            SELECT
                ug.guid,
                ug.parent_user_group_guid
            FROM user_groups ug
            INNER JOIN user_user_groups uug
                ON uug.user_group_guid = ug.guid
            INNER JOIN actors a
                ON a.guid = uug.user_guid
            WHERE a.guid = {userGuid}
            AND a.is_active = true
            AND ug.is_active = true

            UNION ALL

            SELECT
                parent.guid,
                parent.parent_user_group_guid
            FROM user_groups parent
            INNER JOIN user_group_hierarchy child
                ON child.parent_user_group_guid = parent.guid
            WHERE parent.is_active = true
        )
        SELECT apa.partition_guid
        FROM actor_partition_accesses apa
        INNER JOIN actors a
            ON a.guid = apa.actor_guid
        WHERE apa.actor_guid = {userGuid}
        AND a.is_active = true

        UNION

        SELECT ugpa.partition_guid
        FROM user_group_partition_accesses ugpa
        INNER JOIN user_group_hierarchy ugh
            ON ugh.guid = ugpa.user_group_guid;
        """;

        return await context.Database
            .SqlQuery<Guid>(query)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<Guid>> GetAllActivePartitionAccessGuidsFromUserAsync(
        Guid userGuid,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        WITH RECURSIVE user_group_hierarchy AS
        (
            SELECT
                ug.guid,
                ug.parent_user_group_guid
            FROM user_groups ug
            INNER JOIN user_user_groups uug
                ON uug.user_group_guid = ug.guid
            INNER JOIN actors a
                ON a.guid = uug.user_guid
            WHERE a.guid = {userGuid}
            AND a.is_active = true
            AND ug.is_active = true

            UNION ALL

            SELECT
                parent.guid,
                parent.parent_user_group_guid
            FROM user_groups parent
            INNER JOIN user_group_hierarchy child
                ON child.parent_user_group_guid = parent.guid
            WHERE parent.is_active = true
        ),
        granted_partitions AS
        (
            SELECT apa.partition_guid
            FROM actor_partition_accesses apa
            INNER JOIN actors a
                ON a.guid = apa.actor_guid
            WHERE apa.actor_guid = {userGuid}
            AND a.is_active = true

            UNION

            SELECT ugpa.partition_guid
            FROM user_group_partition_accesses ugpa
            INNER JOIN user_group_hierarchy ugh
                ON ugh.guid = ugpa.user_group_guid
        ),
        partition_tree AS
        (
            -- Seed with the partitions granted directly to the user/groups.
            SELECT p.guid, p.parent_partition_guid
            FROM partitions p
            INNER JOIN granted_partitions gp
                ON gp.partition_guid = p.guid

            UNION

            -- Expand downward: every child of an already-included partition is
            -- also accessible (access to a partition implies access to all of
            -- its descendant partitions).
            SELECT child.guid, child.parent_partition_guid
            FROM partitions AS child
            INNER JOIN partition_tree AS parent
                ON child.parent_partition_guid = parent.guid
        )
        SELECT DISTINCT guid AS partition_guid
        FROM partition_tree;
        """;

        var guids = await context.Database
            .SqlQuery<Guid>(query)
            .ToListAsync(cancellationToken);

        return guids;
    }

    public async Task<IReadOnlyCollection<ActionType>> GetAllActivePermissionsFromUserAsync(
        Guid userGuid,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        WITH RECURSIVE user_group_hierarchy AS
        (
            -- Groups directly assigned to the user
            SELECT
                ug.guid,
                ug.parent_user_group_guid
            FROM user_groups ug
            INNER JOIN user_user_groups uug
                ON uug.user_group_guid = ug.guid
            INNER JOIN actors a
                ON a.guid = uug.user_guid
            WHERE a.guid = {userGuid}
              AND a.is_active = true
              AND ug.is_active = true

            UNION ALL

            -- Parent groups
            SELECT
                parent.guid,
                parent.parent_user_group_guid
            FROM user_groups parent
            INNER JOIN user_group_hierarchy child
                ON child.parent_user_group_guid = parent.guid
            WHERE parent.is_active = true
        ),
        all_permissions AS
        (
            -- Direct user permissions
            SELECT ap.action_type AS permission
            FROM actor_permissions ap
            INNER JOIN actors a
                ON a.guid = ap.actor_guid
            WHERE a.guid = {userGuid}
              AND a.is_active = true

            UNION ALL

            -- Permissions inherited from groups
            SELECT ugp.action_type AS permission
            FROM user_group_hierarchy ugh
            INNER JOIN user_group_permissions ugp
                ON ugp.user_group_guid = ugh.guid
        )
        SELECT DISTINCT permission
        FROM all_permissions;
        """;

        var permissions = await context.Database
            .SqlQuery<ActionType>(query)
            .ToListAsync(cancellationToken);

        return permissions;
    }
}
