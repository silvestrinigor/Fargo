using Fargo.Application.Abstractions;
using Fargo.Application.Common;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Partitions;

public sealed record PartitionsQuery(
    Pagination WithPagination,
    IReadOnlyCollection<Guid>? ChildOfAnyOfThesePartitions = null,
    Sort? Sort = null,
    string? Search = null,
    IReadOnlyCollection<Guid>? Guids = null
) : IQuery<PagedResult<PartitionDto>>;

public sealed class PartitionsQueryHandler(
    IActorRepository actorRepository,
    IPartitionQueryRepository partitionRepository,
    ICurrentActor currentActor
) : IQueryHandler<PartitionsQuery, PagedResult<PartitionDto>>
{
    public async Task<PagedResult<PartitionDto>> HandleAsync(
        PartitionsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.GetResolvedActorAsync(currentActor.Guid, currentActor.ActorType, cancellationToken);

        ActorNotFoundFargoApplicationException.ThrowIfNull(actor, currentActor.Guid, currentActor.ActorType);

        actor.ThrowIfPermissionDenied(ActionType.ReadPartition);

        var partitionGuids =
            PartitionQueryFilter.ForPartitionedEntities(
                actor.PartitionAccessGuids,
                query.ChildOfAnyOfThesePartitions);

        var partitions = await partitionRepository.GetManyInfo(
            query.WithPagination, partitionGuids,
            query.Sort,
            query.Search,
            query.Guids,
            cancellationToken);

        return partitions;
    }
}
