using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Events;

namespace Fargo.Application.Queries.Articles;

public sealed record ArticleEventsQuery(
    Pagination WithPagination,
    Guid? ArticleGuid = null,
    ArticleEventType? EventType = null,
    Guid? ActorGuid = null,
    DateTimeOffset? PeriodStart = null,
    DateTimeOffset? PeriodEnd = null,
    Sort? Sort = null
) : IQuery<PagedResult<ArticleEventDto>>;

/// <remarks>
/// Requires <see cref="ActionType.ReadArticleEvents"/>, and only returns events of articles accessible
/// through one of the actor's partitions.
/// </remarks>
public sealed class ArticleEventsQueryHandler(
    IActorRepository actorRepository,
    IArticleEventQueryRepository articleEventQueryRepository,
    ICurrentActor currentActor
) : IQueryHandler<ArticleEventsQuery, PagedResult<ArticleEventDto>>
{
    public async Task<PagedResult<ArticleEventDto>> HandleAsync(
        ArticleEventsQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadArticleEvents);

        return await articleEventQueryRepository.GetManyInfoAsync(
            query.WithPagination,
            actor.PartitionAccessGuids,
            query.ArticleGuid,
            query.EventType,
            query.ActorGuid,
            query.PeriodStart,
            query.PeriodEnd,
            query.Sort,
            cancellationToken);
    }
}
