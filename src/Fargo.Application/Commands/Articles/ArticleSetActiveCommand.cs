using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Articles;

public sealed record ArticleSetActiveCommand(Guid ArticleGuid, bool IsActive) : ICommand;

/// <remarks>
/// Deactivating an article keeps its items and stock; it only blocks new items, new stock events, and new
/// variations, packs, kits and container allow-list entries made from it.
/// </remarks>
public sealed class ArticleSetActiveCommandHandler(
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    ICurrentActor currentActor,
    IArticleEventRepository articleEventRepository,
    TimeProvider timeProvider
) : ICommandHandler<ArticleSetActiveCommand>
{
    public async Task HandleAsync(
        ArticleSetActiveCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ActivateArticle);

        var article = await articleRepository.GetByGuidAsync(command.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, command.ArticleGuid);

        actor.ThrowIfWriteAccessDenied(article);

        // Setting the state the article already has changes nothing, so it records nothing.
        if (article.IsActive == command.IsActive)
        {
            return;
        }

        var occurredAt = timeProvider.GetUtcNow();

        if (command.IsActive)
        {
            article.Activate();

            articleEventRepository.Add(ArticleEvent.NewActivatedEvent(article, occurredAt, actor.Guid));
        }
        else
        {
            article.Deactivate();

            articleEventRepository.Add(ArticleEvent.NewDeactivatedEvent(article, occurredAt, actor.Guid));
        }
    }
}
