using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: the shared stock lock of the article is held until the commit, so a
/// retention run cannot compact the article between the horizon check and the insert.
/// </remarks>
public sealed record ArticleItemEventCreateCommand(ArticleItemEventCreateDto Create, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <remarks>
/// Only valid for an event-tracked article; entity-tracked articles record stock through their
/// individual <see cref="Item"/> instances. The event cannot be dated before the stock history horizon of the article,
/// the cutoff of its latest compaction, because those events were replaced by opening balances.
/// </remarks>
public sealed class ArticleItemEventCreateCommandHandler(
    ItemService itemService,
    ActorResolver actorService,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IArticleItemEventRepository itemEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ArticleItemEventCreateCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleItemEventCreateCommand command, CancellationToken cancellationToken = default)
    {
        var create = command.Create;

        var actor = await actorService.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        // Losing and finding stock is an inventory adjustment, with its own permission.
        actor.ThrowIfPermissionDenied(create.EventType is ArticleItemEventType.Lost or ArticleItemEventType.Found
            ? ActionType.MarkItemLost
            : ActionType.CreateItem);

        var article = await articleRepository.GetByGuidAsync(create.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, create.ArticleGuid);

        actor.ThrowIfAccessDenied(article);

        var occurredAt = create.OccurredAt ?? timeProvider.GetUtcNow();

        // Shared: stock writers do not wait for each other, only for a compaction of the same article. The horizon is
        // read after the lock, so a compaction that committed first is seen.
        await stockHistoryRepository.AcquireArticleStockLockAsync(article.Guid, exclusive: false, cancellationToken);

        if (await stockHistoryRepository.GetHorizonAsync(article.Guid, cancellationToken) is { } horizon && occurredAt < horizon)
        {
            throw new FargoApplicationException(
                $"The event cannot be dated before {horizon:O}, the stock history horizon of article '{article.Guid}': "
                + "older stock events were compacted into opening balances by event retention.",
                FargoErrorType.InvalidOperation);
        }

        // Event-tracked stock always lives in a container: a creation or a found event needs a destination, a deletion or a
        // lost event an origin, and a movement both. Other domain invariants (event-tracked article, positive quantity, container
        // types) are enforced by the factories.
        var itemEvent = create.EventType switch
        {
            ArticleItemEventType.Moviment => ArticleItemEvent.NewMovimentEvent(
                article,
                await ResolveRequiredContainerAsync(create.FromItemContainerGuid, "fromItemContainerGuid", create.EventType, actor, cancellationToken),
                await ResolveRequiredContainerAsync(create.ToItemContainerGuid, "toItemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ArticleItemEventType.Creation => ArticleItemEvent.NewCreationEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ArticleItemEventType.Deletion => ArticleItemEvent.NewDeletionEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ArticleItemEventType.Lost => ArticleItemEvent.NewLostEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ArticleItemEventType.Found => ArticleItemEvent.NewFoundEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            _ => throw new FargoCoreException(
                $"Unsupported item event type '{create.EventType}'.", FargoErrorType.InvalidOperation),
        };

        // Stock that enters a container (a creation or a movement) can be checked against the container's maximum mass and
        // maximum volume.
        if ((create.EnforceMaxMass || create.EnforceMaxVolume) && itemEvent.ToItemContainerGuid is { } destinationGuid)
        {
            var destination = await itemRepository.GetByGuidAsync(destinationGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(destination, destinationGuid);

            await itemRepository.AcquireContainerCapacityLockAsync(destinationGuid, cancellationToken);

            if (create.EnforceMaxMass)
            {
                await itemService.ValidateMassCapacityAsync(
                    destination, ItemService.MassOf(article, create.Quantity.Value), cancellationToken);
            }

            if (create.EnforceMaxVolume)
            {
                await itemService.ValidateVolumeCapacityAsync(
                    destination, ItemService.VolumeOf(article, create.Quantity.Value), cancellationToken);
            }
        }

        itemEventRepository.Add(itemEvent);

        return itemEvent.Guid;
    }

    private async Task<Item> ResolveRequiredContainerAsync(
        Guid? containerGuid,
        string fieldName,
        ArticleItemEventType eventType,
        SecurityPrincipal actor,
        CancellationToken cancellationToken)
    {
        if (containerGuid is not { } guid)
        {
            throw new FargoApplicationException(
                $"A {eventType} event needs '{fieldName}': event-tracked stock must be inside a container.",
                FargoErrorType.InvalidOperation);
        }

        var container = await itemRepository.GetByGuidAsync(guid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(container, guid);

        actor.ThrowIfAccessDenied(container);

        return container;
    }
}
