using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleSetActiveCommand(Guid ArticleGuid, bool IsActive) : ICommand;

/// <remarks>
/// Deactivating an article keeps its items and stock; it only blocks new items, new stock events, and new
/// variations, packs, kits and container allow-list entries made from it.
/// </remarks>
public sealed class ArticleSetActiveCommandHandler(
    ActorResolver actorService,
    IArticleRepository articleRepository,
    ICurrentActor currentActor
) : ICommandHandler<ArticleSetActiveCommand>
{
    public async Task HandleAsync(
        ArticleSetActiveCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorService.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ActivateArticle);

        var article = await articleRepository.GetByGuidAsync(command.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, command.ArticleGuid);

        actor.ThrowIfAccessDenied(article);

        if (command.IsActive)
        {
            article.Activate();
        }
        else
        {
            article.Deactivate();
        }
    }
}