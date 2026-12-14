using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleCreateVariationCommand(ArticleCreateVariationDto Create) : ICommand<Guid>;

/// <remarks>
/// Creates a variation of another article; the variation is tracked like its source.
/// </remarks>
public sealed class ArticleCreateVariationCommandHandler(
    ArticleService articleService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IArticleEventRepository articleEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ArticleCreateVariationCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleCreateVariationCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateArticle);

        var create = command.Create;

        var fromArticle = await ArticleCreateHelper.ResolveSourceAsync(create.FromArticleGuid, articleRepository, actor, cancellationToken);

        var article = Article.NewArticleVariation(create.Name, fromArticle);

        await ArticleCreateHelper.ApplyCommonAndPersistAsync(
            article, create, articleService, articleRepository, partitionRepository, actorRepository, articleEventRepository, actor, timeProvider, cancellationToken);

        return article.Guid;
    }
}
