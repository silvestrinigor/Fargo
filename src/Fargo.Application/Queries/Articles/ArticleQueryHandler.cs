using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Articles;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
namespace Fargo.Application.Queries.Articles;

public sealed class ArticleQueryHandler(
    IActorRepository actorRepository, IArticleQueryRepository articleRepository,
    ICurrentActor currentActor
) : IQueryHandler<ArticleByGuidQuery, ArticleDto?>,
    IQueryHandler<ArticleByExternalIdQuery, ArticleDto?>
{
    public async Task<ArticleDto?> HandleAsync(
        ArticleByGuidQuery query, CancellationToken cancellationToken = default)
    {
        var article = await QueryAsync(
            (repository, partitions, ct) => repository.GetInfoByGuidAsync(query.ArticleGuid, partitions, ct),
            cancellationToken);

        return article;
    }

    public async Task<ArticleDto?> HandleAsync(
        ArticleByExternalIdQuery query, CancellationToken cancellationToken = default)
    {
        var article = await QueryAsync(
            (repository, partitions, ct) => repository.GetInfoByExternalIdAsync(query.ArticleExternalId, partitions, ct),
            cancellationToken);

        return article;
    }

    private async Task<ArticleDto?> QueryAsync(
        Func<IArticleQueryRepository, IReadOnlyCollection<Guid>, CancellationToken, Task<ArticleDto?>> lookup,
        CancellationToken cancellationToken)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReadArticle);

        return await lookup(articleRepository, actor.PartitionAccessGuids, cancellationToken);
    }
}
