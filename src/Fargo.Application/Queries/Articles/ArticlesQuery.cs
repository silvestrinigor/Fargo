using Fargo.Application.Abstractions;
using Fargo.Application.Common;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Paging;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;

namespace Fargo.Application.Queries.Articles;

/// <param name="Sort">For example <c>name</c> or <c>-name</c>.</param>
/// <param name="Search">Case-insensitive match against the name or description, the exact external id, or a full GUID.</param>
public sealed record ArticlesQuery(
    Pagination WithPagination,
    IReadOnlyCollection<Guid>? ChildOfAnyOfThesePartitions = null,
    Sort? Sort = null,
    string? Search = null,
    IReadOnlyCollection<Guid>? Guids = null
) : IQuery<PagedResult<ArticleSummaryDto>>;

public sealed class ArticlesQueryHandler(
    IActorRepository actorRepository,
    IArticleQueryRepository articleRepository,
    ICurrentActor currentActor
) : IQueryHandler<ArticlesQuery, PagedResult<ArticleSummaryDto>>
{
    public async Task<PagedResult<ArticleSummaryDto>> HandleAsync(ArticlesQuery query, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadArticle);

        var partitionGuids =
            PartitionQueryFilter.ForPartitionedEntities(
                actor.PartitionAccessGuids,
                query.ChildOfAnyOfThesePartitions
            );

        var articles = await articleRepository.GetManyInfoOrderedByGuidAsync(
            query.WithPagination,
            partitionGuids,
            query.Sort,
            query.Search,
            query.Guids,
            cancellationToken
        );

        return articles;
    }
}
