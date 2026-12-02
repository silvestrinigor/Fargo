using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.Containers;

public sealed record ContainerEventsQuery(
    Pagination WithPagination,
    Guid? ContainerGuid = null,
    ContainerEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<ContainerEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadContainerEvents"/>, and only returns events of container items accessible
/// through one of the actor's partitions.
/// </remarks>
public sealed class ContainerEventsQueryHandler(
    ActorResolver actorResolver,
    IContainerEventQueryRepository containerEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<ContainerEventsQuery, PagedResult<ContainerEventDto>>
{
    public async Task<PagedResult<ContainerEventDto>> HandleAsync(
        ContainerEventsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var actor = await actorResolver.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadContainerEvents);

        return await containerEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.ContainerGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken);
    }
}