using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Entities;
using Fargo.Application.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class EntityQueryRepository(FargoDbContext context) : IEntityQueryRepository
{
    public Task<EntityDto?> GetInfoByGuidAsync(
        Guid entityGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
        => context.Entities
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                entity => entity.Partitions,
                partition => partition.PartitionGuid)
            .Where(entity => entity.Guid == entityGuid)
            .Select(entity => new EntityDto(
                entity.Guid,
                entity.EntityType,
                entity.Name,
                entity.Description,
                entity.Partitions.Select(partition => partition.PartitionGuid).ToArray()))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<EntityDto>> GetManyInfoByGuidsAsync(
        IReadOnlyCollection<Guid> guids,
        Pagination pagination,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
    {
        if (guids.Count == 0)
        {
            return new PagedResult<EntityDto>([], 0, pagination.Page.Value, pagination.Limit.Value);
        }

        var query = context.Entities
            .AsNoTracking()
            .WherePartitionAccessible(
                childOfAnyOfThesePartitions,
                entity => entity.Partitions,
                partition => partition.PartitionGuid)
            .Where(entity => guids.Contains(entity.Guid));

        var totalCount = await query.CountAsync(cancellationToken);

        var entities = await query
            .OrderBy(entity => entity.Guid)
            .WithPagination(pagination)
            .Select(entity => new EntityDto(
                entity.Guid,
                entity.EntityType,
                entity.Name,
                entity.Description,
                entity.Partitions.Select(partition => partition.PartitionGuid).ToArray()))
            .ToListAsync(cancellationToken);

        return new PagedResult<EntityDto>(entities, totalCount, pagination.Page.Value, pagination.Limit.Value);
    }
}
