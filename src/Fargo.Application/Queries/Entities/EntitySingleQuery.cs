using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Entities;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Entities;

/// <summary>
/// The kind-independent information of one entity. Null when it does not exist or the actor has no access to any
/// of its partitions.
/// </summary>
public sealed record EntitySingleQuery(Guid EntityGuid) : IQuery<EntityDto?>;

public sealed class EntitySingleQueryHandler(
    IActorRepository actorRepository,
    IEntityQueryRepository entityRepository,
    ICurrentActor currentActor
) : IQueryHandler<EntitySingleQuery, EntityDto?>
{
    public async Task<EntityDto?> HandleAsync(EntitySingleQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        return await entityRepository.GetInfoByGuidAsync(
            query.EntityGuid,
            actor.PartitionAccessGuids,
            cancellationToken);
    }
}
