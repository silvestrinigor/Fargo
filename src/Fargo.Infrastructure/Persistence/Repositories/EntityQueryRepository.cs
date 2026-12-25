using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Entities;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Persistence.Repositories;

public sealed class EntityQueryRepository(FargoDbContext context) : IEntityQueryRepository
{
    public Task<EntityDto?> GetInfoByGuidAsync(
        Guid entityGuid,
        IReadOnlyCollection<Guid>? childOfAnyOfThesePartitions = null,
        CancellationToken cancellationToken = default)
        => WhereAccessible(context.Entities.AsNoTracking(), childOfAnyOfThesePartitions)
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

        var query = WhereAccessible(context.Entities.AsNoTracking(), childOfAnyOfThesePartitions)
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

    // A partition is not placed in entity_partitions, so the shared filter never matches one. As in
    // PartitionRepository, a partition is accessible when it is in the access set itself or its parent is. Without
    // this, every partition (those of an article or a user included) resolved as restricted, even for an administrator.
    private IQueryable<Entity> WhereAccessible(IQueryable<Entity> query, IReadOnlyCollection<Guid>? partitionGuids)
    {
        if (partitionGuids is null)
        {
            return query;
        }

        return query.Where(entity =>
            entity.Partitions.Any(link => partitionGuids.Contains(link.PartitionGuid)) ||
            context.Partitions.Any(partition =>
                partition.Guid == entity.Guid &&
                (partitionGuids.Contains(partition.Guid) ||
                 (partition.ParentPartitionGuid != null && partitionGuids.Contains(partition.ParentPartitionGuid.Value)))));
    }
}
