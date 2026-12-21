using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <remarks>
/// An item that is not in a container is left as it is and records no movement.
/// </remarks>
public sealed record ItemRemoveFromContainerCommand(Guid ItemGuid) : ICommand;

public sealed class ItemRemoveFromContainerCommandHandler(
    IActorRepository actorRepository,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    IStockEventRepository stockEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemRemoveFromContainerCommand>
{
    public async Task HandleAsync(ItemRemoveFromContainerCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.MoveItem);

        var item = await itemRepository.GetByGuidAsync(command.ItemGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(item, command.ItemGuid);

        actor.ThrowIfWriteAccessDenied(item);

        if (item.ParentItemContainerGuid is null)
        {
            return;
        }

        var previousParentGuid = item.ParentItemContainerGuid;

        item.RemoveFromContainers();

        var now = timeProvider.GetUtcNow();

        var correlationGuid = Guid.NewGuid();

        itemEventRepository.Add(ItemEvent.NewMovedEvent(item, previousParentGuid, now, actor.Guid, correlationGuid));

        foreach (var stockEvent in StockEvent.NewItemStockRelocatedEvents(item, previousParentGuid, null, correlationGuid, now, actor.Guid))
        {
            stockEventRepository.Add(stockEvent);
        }
    }
}
