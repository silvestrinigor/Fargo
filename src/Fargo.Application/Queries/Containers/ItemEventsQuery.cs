using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Containers;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.Containers;

public sealed record ItemEventsQuery(
    Pagination WithPagination,
    Guid? ItemGuid = null,
    ItemEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null,
    Guid? ArticleGuid = null,
    Guid? CorrelationGuid = null
) : IQuery<PagedResult<ItemEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadItemEvents"/>, and only returns events of items accessible
/// through one of the actor's partitions. A stock event belongs to its container, so it follows the container's
/// partitions, not the article's.
/// </remarks>
public sealed class ItemEventsQueryHandler(
    IActorRepository actorRepository,
    IItemEventQueryRepository itemEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<ItemEventsQuery, PagedResult<ItemEventDto>>
{
    public async Task<PagedResult<ItemEventDto>> HandleAsync(
        ItemEventsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadItemEvents);

        return await itemEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.ItemGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            query.ArticleGuid,
            query.CorrelationGuid,
            cancellationToken);
    }
}
