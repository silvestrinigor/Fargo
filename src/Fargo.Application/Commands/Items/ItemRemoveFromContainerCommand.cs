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
    IArticleItemEventRepository articleItemEventRepository,
    IItemEventRepository itemEventRepository,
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

        actor.ThrowIfAccessDenied(item);

        if (item.ParentItemContainerGuid is null)
        {
            return;
        }

        var previousParentGuid = item.ParentItemContainerGuid;

        item.RemoveFromContainers();

        var now = timeProvider.GetUtcNow();

        // A lost item already left active stock when it was marked lost, so removing it from its container records
        // only the item history, not a stock movement that would double-count it.
        if (item.Status != ItemStatus.Lost)
        {
            articleItemEventRepository.Add(ArticleItemEvent.NewItemMovedEvent(item, previousParentGuid, now, actor.Guid));
        }

        itemEventRepository.Add(ItemEvent.NewMovedEvent(item, previousParentGuid, now, actor.Guid));
    }
}
