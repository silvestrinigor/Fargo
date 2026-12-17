using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleCreatePackCommand(ArticleCreatePackDto Create) : ICommand<Guid>;

/// <remarks>
/// Creates a pack of another article. The pack follows its source's tracking mode unless the request asks for an
/// entity-tracked pack of an event-tracked source.
/// </remarks>
public sealed class ArticleCreatePackCommandHandler(
    ArticleService articleService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IArticleEventRepository articleEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ArticleCreatePackCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleCreatePackCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateArticle);

        var create = command.Create;

        var fromArticle = await ArticleCreateHelper.ResolveSourceAsync(create.FromArticleGuid, articleRepository, actor, cancellationToken);

        var article = Article.NewArticlePack(create.Name, fromArticle, create.Quantity, create.TrackingMode);

        await ArticleCreateHelper.ApplyCommonAndPersistAsync(
            article, create, articleService, articleRepository, partitionRepository, articleEventRepository, actor, timeProvider, cancellationToken);

        return article.Guid;
    }
}
