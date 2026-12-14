using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleCreateCommand(ArticleCreateDto Create) : ICommand<Guid>;

/// <remarks>
/// Creates a plain (default) article. Variations, packs, kits and containers have their own commands.
/// </remarks>
public sealed class ArticleCreateCommandHandler(
    ArticleService articleService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IArticleEventRepository articleEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ArticleCreateCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleCreateCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateArticle);

        var create = command.Create;

        var article = Article.NewArticle(create.Name, create.TrackingMode ?? ArticleTrackingMode.Entity);

        await ArticleCreateHelper.ApplyCommonAndPersistAsync(
            article, create, articleService, articleRepository, partitionRepository, actorRepository, articleEventRepository, actor, timeProvider, cancellationToken);

        return article.Guid;
    }
}
