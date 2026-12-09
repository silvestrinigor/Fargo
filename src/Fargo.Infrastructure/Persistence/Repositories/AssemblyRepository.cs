using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Assemblies;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class AssemblyRepository(FargoDbContext context) : IAssemblyRepository, IAssemblyQueryRepository
{
    public void Add(Assembly assembly) => context.Assemblies.Add(assembly);

    public Task<AssemblyDto?> GetInfoByGuidAsync(
        Guid assemblyGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        return ApplyPartitionFilter(context.Assemblies.AsNoTracking(), childOfAnyOfThesePartitions)
            .Where(assembly => assembly.Guid == assemblyGuid)
            .Select(AssemblyDtoMappings.Projection)
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static readonly Sort DefaultSort = new("occurredat", SortDirection.Ascending);

    private static readonly IReadOnlyDictionary<string, Expression<Func<Assembly, object?>>> AssemblySortFields =
        new Dictionary<string, Expression<Func<Assembly, object?>>>
        {
            ["occurredat"] = a => a.OccurredAt,
            ["articleguid"] = a => a.ArticleGuid,
            ["direction"] = a => a.Direction,
        };

    public async Task<PagedResult<AssemblyDto>> GetManyInfoAsync(
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        Guid? articleGuid = null,
        AssemblyDirection? direction = null,
        DateTimeOffset? periodStart = null,
        DateTimeOffset? periodEnd = null,
        Sort? sort = null,
        CancellationToken cancellationToken = default)
    {
        var queryFiltered = ApplyPartitionFilter(context.Assemblies.AsNoTracking(), childOfAnyOfThesePartitions);

        if (articleGuid is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.ArticleGuid == articleGuid);
        }

        if (direction is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.Direction == direction);
        }

        if (periodStart is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.OccurredAt >= periodStart);
        }

        if (periodEnd is not null)
        {
            queryFiltered = queryFiltered.Where(a => a.OccurredAt <= periodEnd);
        }

        var totalCount = await queryFiltered.CountAsync(cancellationToken);

        var assemblies = await queryFiltered
            .ApplySort(sort, AssemblySortFields, DefaultSort, a => a.Guid)
            .WithPagination(pagination)
            .Select(AssemblyDtoMappings.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<AssemblyDto>(
            assemblies,
            totalCount,
            pagination.Page.Value,
            pagination.Limit.Value,
            sort ?? DefaultSort);
    }

    private static IQueryable<Assembly> ApplyPartitionFilter(
        IQueryable<Assembly> query,
        IReadOnlyCollection<Guid>? partitionGuids)
        => query.WherePartitionAccessible(
            partitionGuids,
            assembly => assembly.Article.Partitions,
            partition => partition.PartitionGuid);
}
