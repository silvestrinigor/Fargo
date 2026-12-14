using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Stock;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.Stock;

public sealed record StockEventsQuery(
    Pagination WithPagination,
    Guid? ContainerGuid = null,
    Guid? ArticleGuid = null,
    StockEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null,
    Guid? CorrelationGuid = null
) : IQuery<PagedResult<StockEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadItemEvents"/>, and only returns stock events of containers accessible through
/// one of the actor's partitions. A stock event belongs to its container, so it follows the container's partitions,
/// not the article's.
/// </remarks>
public sealed class StockEventsQueryHandler(
    IActorRepository actorRepository,
    IStockEventQueryRepository stockEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<StockEventsQuery, PagedResult<StockEventDto>>
{
    public async Task<PagedResult<StockEventDto>> HandleAsync(
        StockEventsQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadItemEvents);

        return await stockEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.ContainerGuid,
            query.ArticleGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            query.CorrelationGuid,
            cancellationToken);
    }
}
