using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.Items;

public sealed record ArticleItemEventsQuery(
    Pagination WithPagination,
    Guid? ArticleGuid = null,
    ArticleItemEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<ArticleItemEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadArticleItemEvents"/>, and only returns events of articles accessible
/// through one of the actor's partitions.
/// </remarks>
public sealed class ArticleItemEventsQueryHandler(
    IActorRepository actorRepository,
    IArticleItemEventQueryRepository itemEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<ArticleItemEventsQuery, PagedResult<ArticleItemEventDto>>
{
    public async Task<PagedResult<ArticleItemEventDto>> HandleAsync(ArticleItemEventsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadArticleItemEvents);

        var result = await itemEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.ArticleGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken
        );

        return result;
    }
}
