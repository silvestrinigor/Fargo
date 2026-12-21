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

/// <remarks>
/// The item's events go with it. Its container keeps a <see cref="StockEventType.StockRemoved"/> event, which is the only
/// record of the deletion. Deleting a container deletes every item inside it, and their containers with them, so those
/// items leave no stock event.
/// </remarks>
public sealed class ItemDeleteCommandHandler(
    IActorRepository actorRepository,
    IItemRepository itemRepository,
    IStockEventRepository stockEventRepository,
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

        actor.ThrowIfWriteAccessDenied(item);

        item.ValidateCanBeDeleted();

        // The items inside a container are deleted with it. They are loaded and removed one by one, rather than left to
        // the database, so the deletion of each is published.
        var containedItems = await itemRepository.GetContainedItemsAsync(item.Guid, cancellationToken);

        foreach (var containedItem in await itemRepository.GetManyByGuidsAsync([.. containedItems.Select(c => c.ItemGuid)], cancellationToken))
        {
            itemRepository.Remove(containedItem);
        }

        if (item.ParentItemContainerGuid is { } parentGuid)
        {
            stockEventRepository.Add(StockEvent.NewItemStockRemovedEvent(
                item, parentGuid, Guid.NewGuid(), timeProvider.GetUtcNow(), actor.Guid));
        }

        itemRepository.Remove(item);
    }
}
