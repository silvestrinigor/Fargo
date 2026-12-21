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
}
