using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

public sealed record ItemEventCreateCommand(Guid ArticleGuid, ItemEventCreateDto Create, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand;

/// <remarks>
/// Only valid for an event-tracked article; entity-tracked articles record stock through their
/// individual <see cref="Item"/> instances.
/// </remarks>
public sealed class ItemEventCreateCommandHandler(
    ActorResolver actorService,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemEventCreateCommand, Guid>
{
    public async Task<Guid> HandleAsync(ItemEventCreateCommand command, CancellationToken cancellationToken = default)
    {
        var create = command.Create;

        var actor = await actorService.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateItem);

        var article = await articleRepository.GetByGuidAsync(command.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, command.ArticleGuid);

        actor.ThrowIfAccessDenied(article);

        var occurredAt = create.OccurredAt ?? timeProvider.GetUtcNow();

        // Event-tracked stock always lives in a container: a creation needs a destination, a deletion an origin,
        // and a movement both. Other domain invariants (event-tracked article, positive quantity, container
        // types) are enforced by the factories.
        var itemEvent = create.EventType switch
        {
            ItemEventType.Moviment => ItemEvent.NewMovimentEvent(
                article,
                await ResolveRequiredContainerAsync(create.FromItemContainerGuid, "fromItemContainerGuid", create.EventType, actor, cancellationToken),
                await ResolveRequiredContainerAsync(create.ToItemContainerGuid, "toItemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ItemEventType.Creation => ItemEvent.NewCreationEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ItemEventType.Deletion => ItemEvent.NewDeletionEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            _ => throw new FargoCoreException(
                $"Unsupported item event type '{create.EventType}'.", FargoErrorType.InvalidOperation),
        };

        itemEventRepository.Add(itemEvent);

        return itemEvent.Guid;
    }

    private async Task<Item> ResolveRequiredContainerAsync(
        Guid? containerGuid,
        string fieldName,
        ItemEventType eventType,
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
