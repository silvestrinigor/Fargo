using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

public sealed record ItemDeleteCommand(
    Guid ItemGuid
) : ICommand;

public sealed class ItemDeleteCommandHandler(
    IActorRepository actorRepository,
    IItemRepository itemRepository,
    IArticleItemEventRepository articleItemEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemDeleteCommand>
{
    public async Task HandleAsync(
        ItemDeleteCommand command,
        CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.DeleteItem);

        var item = await itemRepository.GetByGuidAsync(command.ItemGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(item, command.ItemGuid);

        actor.ThrowIfAccessDenied(item);

        item.ValidateCanBeDeleted();

        var now = timeProvider.GetUtcNow();

        // Deleting a container deletes the items inside it in the database, so each one needs its own event. Consumed
        // components are not stock, so they get none.
        var containedItems = await itemRepository.GetContainedItemsAsync(item.Guid, cancellationToken);

        foreach (var containedItem in containedItems)
        {
            articleItemEventRepository.Add(ArticleItemEvent.NewContainedItemDeletedEvent(containedItem.ItemGuid, containedItem.ArticleGuid, containedItem.ParentItemGuid, now, actor.Guid));
        }

        // A lost item already left active stock when it was marked lost, so deleting it records no stock removal that
        // would double-count it.
        if (item.Status != ItemStatus.Lost)
        {
            articleItemEventRepository.Add(ArticleItemEvent.NewItemDeletedEvent(item, now, actor.Guid));
        }

        itemRepository.Remove(item);
    }
}
