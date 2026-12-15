using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleCreateKitCommand(ArticleCreateKitDto Create) : ICommand<Guid>;

/// <remarks>
/// Creates a kit from its components; the kit is tracked like its components, which must all share one tracking mode
/// (enforced by <see cref="Article.NewArticleKit"/>).
/// </remarks>
public sealed class ArticleCreateKitCommandHandler(
    ArticleService articleService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    IArticleEventRepository articleEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ArticleCreateKitCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleCreateKitCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateArticle);

        var create = command.Create;

        if (create.KitComponents is null || create.KitComponents.Count == 0)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ArticleKitWithoutComponents,
                "A kit needs at least one component.",
                FargoErrorType.InvalidOperation);
        }

        var kitComponents = new List<(Article, Scalar)>();

        foreach (var component in create.KitComponents)
        {
            var fromArticle = await ArticleCreateHelper.ResolveSourceAsync(component.ArticleGuid, articleRepository, actor, cancellationToken);

            kitComponents.Add((fromArticle, component.Quantity));
        }

        var article = Article.NewArticleKit(create.Name, kitComponents);

        await ArticleCreateHelper.ApplyCommonAndPersistAsync(
            article, create, articleService, articleRepository, partitionRepository, articleEventRepository, actor, timeProvider, cancellationToken);

        return article.Guid;
    }
}
