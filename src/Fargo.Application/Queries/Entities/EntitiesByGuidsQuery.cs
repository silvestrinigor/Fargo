using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Entities;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Entities;

/// <summary>
/// The kind-independent information (kind, optional name, description, partitions) of the given entities, of any
/// kind, for the ones the actor can access. Resolves many references to their names in one request; entities the
/// actor cannot access are left out, so the caller shows those as restricted.
/// </summary>
public sealed record EntitiesByGuidsQuery(
    IReadOnlyCollection<Guid> Guids,
    Pagination WithPagination
) : IQuery<PagedResult<EntityDto>>;

public sealed class EntitiesByGuidsQueryHandler(
    IActorRepository actorRepository,
    IEntityQueryRepository entityRepository,
    ICurrentActor currentActor
) : IQueryHandler<EntitiesByGuidsQuery, PagedResult<EntityDto>>
{
    public async Task<PagedResult<EntityDto>> HandleAsync(
        EntitiesByGuidsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        return await entityRepository.GetManyInfoByGuidsAsync(
            query.Guids,
            query.WithPagination,
            actor.PartitionAccessGuids,
            cancellationToken);
    }
}
