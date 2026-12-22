using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Partitions;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class PartitionRepository(FargoDbContext context) : IPartitionRepository, IPartitionQueryRepository
{
    public void Add(Partition partition) => context.Partitions.Add(partition);

    public void Remove(Partition partition) => context.Partitions.Remove(partition);

    // Single global key: a cycle can span partitions whose only shared node is along their paths, so a
    // per-partition key cannot reliably serialize the conflicting re-parents. Cheap in practice, because the
    // caller takes the lock only when assigning a parent partition.
    private const long HierarchyLockKey = 0x_7A60_C017_A10C_2702;

    public async Task AcquireHierarchyLockAsync(CancellationToken cancellationToken = default)
    {
        // Transaction-scoped advisory lock: released when the surrounding transaction ends, so it must run
        // inside one (the partition-update command runs under the transactional unit-of-work
        // decorator); otherwise it would release after this statement.
        FormattableString query = $"SELECT pg_advisory_xact_lock({HierarchyLockKey})";

        await context.Database.ExecuteSqlInterpolatedAsync(query, cancellationToken);
    }

    public Task<Partition?> GetByGuidAsync(Guid entityGuid, CancellationToken cancellationToken = default)
    {
        return context.Partitions
        .SingleOrDefaultAsync(partition => partition.Guid == entityGuid, cancellationToken);
    }

    public Task<PartitionDto?> GetInfoByGuid(
        Guid entityGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        bool? notChildOfAnyPartition = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
            context.Partitions.AsNoTracking(),
            childOfAnyOfThesePartitions);

        return queryFiltered
        .Where(partition => partition.Guid == entityGuid)
        .Select(PartitionDtoMappings.Projection)
        .SingleOrDefaultAsync(cancellationToken);
    }

    private static readonly Sort DefaultSort = new("name", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<Partition, object?>>> PartitionSortFields =
        new Dictionary<string, Expression<Func<Partition, object?>>>
        {
            ["guid"] = p => p.Guid,
            ["name"] = p => p.Name,
            ["description"] = p => p.Description,
        };

    public async Task<PagedResult<PartitionDto>> GetManyInfo(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Sort? sort = null,
        string? search = null,
        IReadOnlyCollection<Guid>? guids = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(
                context.Partitions
                    .AsNoTracking(),
                childOfAnyOfThesePartitions);

        queryFiltered = ApplySearch(queryFiltered, search);

        // The API binds a missing guids parameter to an empty array, so empty means "no filter".
        if (guids is { Count: > 0 })
        {
            queryFiltered = queryFiltered.Where(p => guids.Contains(p.Guid));
        }

        var totalCount = await queryFiltered.CountAsync(cancellationToken);

        var partitions = await queryFiltered
            .ApplySort(sort, PartitionSortFields, DefaultSort, p => p.Guid)
            .WithPagination(pagination)
            .Select(PartitionDtoMappings.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<PartitionDto>(
            partitions,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    private static IQueryable<Partition> ApplySearch(IQueryable<Partition> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return query;
        }

        var pattern = $"%{SearchPattern.Escape(search.Trim())}%";

        return query.Where(p =>
            EF.Functions.ILike((string)p.Name, pattern, SearchPattern.EscapeChar)
            || EF.Functions.ILike((string)p.Description, pattern, SearchPattern.EscapeChar));
    }

    public async Task<IReadOnlyCollection<Guid>> GetDescendantGuidsAsync(
        Guid partitionGuid,
        bool includeRoot = true,
        CancellationToken cancellationToken = default)
    {
        FormattableString query = $"""
        WITH RECURSIVE partition_tree AS
        (
            SELECT guid, parent_partition_guid
            FROM partitions
            WHERE guid = {partitionGuid}

            UNION ALL

            SELECT child.guid, child.parent_partition_guid
            FROM partitions AS child
            INNER JOIN partition_tree AS parent
                ON child.parent_partition_guid = parent.guid
        )
        SELECT guid
        FROM partition_tree
        """;

        var guids = await context.Database
            .SqlQuery<Guid>(query)
            .ToListAsync(cancellationToken);

        if (!includeRoot)
        {
            guids.RemoveAll(guid => guid == partitionGuid);
        }

        return guids;
    }

    public async Task<IReadOnlyCollection<Guid>> GetDescendantGuidsAsync(
        IReadOnlyCollection<Guid> partitionGuids,
        bool includeRoots = true,
        CancellationToken cancellationToken = default)
    {
        if (partitionGuids.Count == 0)
        {
            return [];
        }

        var result = new HashSet<Guid>();

        foreach (var partitionGuid in partitionGuids.Distinct())
        {
            var descendants = await GetDescendantGuidsAsync(
                partitionGuid,
                includeRoots,
                cancellationToken);

            result.UnionWith(descendants);
        }

        return [.. result];
    }

    private static IQueryable<Partition> ApplyPartitionFilter(
        IQueryable<Partition> query,
        IReadOnlyCollection<Guid>? partitionGuids
    )
    {
        if (partitionGuids is null)
        {
            return query;
        }

        // A partition is visible when the actor has access to it directly (its
        // own GUID is in the access set) or when it is a child of an accessible
        // partition. The direct-access case is essential for root partitions
        // such as the global partition, whose ParentPartitionGuid is null and
        // which would otherwise never match the parent-based condition.
        return query.Where(partition =>
            partitionGuids.Contains(partition.Guid) ||
            (partition.ParentPartitionGuid != null &&
             partitionGuids.Contains(partition.ParentPartitionGuid.Value)));
    }

    public async Task<bool> HasChildrenAsync(Guid partitionGuid, CancellationToken cancellationToken = default)
    {
        if (await context.Partitions.AnyAsync(p => p.ParentPartitionGuid == partitionGuid, cancellationToken))
        {
            return true;
        }

        return false;
    }
}
