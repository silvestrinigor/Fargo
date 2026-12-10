using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Partitions;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.Partitions;

public sealed record PartitionEventsQuery(
    Pagination WithPagination,
    Guid? PartitionGuid = null,
    PartitionEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<PartitionEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadPartitionEvents"/>, and only returns events of partitions accessible
/// through one of the actor's partitions.
/// </remarks>
public sealed class PartitionEventsQueryHandler(
    IActorRepository actorRepository,
    IPartitionEventQueryRepository partitionEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<PartitionEventsQuery, PagedResult<PartitionEventDto>>
{
    public async Task<PagedResult<PartitionEventDto>> HandleAsync(
        PartitionEventsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadPartitionEvents);

        return await partitionEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.PartitionGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken);
    }
}
