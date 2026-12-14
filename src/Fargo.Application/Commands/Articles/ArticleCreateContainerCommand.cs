using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleCreateContainerCommand(ArticleCreateContainerDto Create) : ICommand<Guid>;

/// <remarks>
/// Creates a container article, which is always entity-tracked.
/// </remarks>
public sealed class ArticleCreateContainerCommandHandler(
    ArticleService articleService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IArticleEventRepository articleEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ArticleCreateContainerCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleCreateContainerCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateArticle);

        var create = command.Create;

        var allowedArticles = new List<(Article Article, Scalar? MaxQuantity)>();

        if (create.AllowedArticles is { Count: > 0 } allowedArticleDtos)
        {
            foreach (var allowed in allowedArticleDtos)
            {
                var allowedArticle = await ArticleCreateHelper.ResolveSourceAsync(allowed.ArticleGuid, articleRepository, actor, cancellationToken);

                allowedArticles.Add((allowedArticle, allowed.MaxQuantity));
            }
        }

        var article = Article.NewArticleContainer(create.Name, create.MaxMass, allowedArticles, create.MaxVolume);

        await ArticleCreateHelper.ApplyCommonAndPersistAsync(
            article, create, articleService, articleRepository, partitionRepository, actorRepository, articleEventRepository, actor, timeProvider, cancellationToken);

        return article.Guid;
    }
}
