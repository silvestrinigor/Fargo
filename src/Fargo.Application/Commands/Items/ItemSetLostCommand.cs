using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// Marks an item lost or found. A lost item leaves its container, remembering it, and cannot be moved until it is
/// found. What is inside a lost container stays inside it.
/// </summary>
/// <remarks>
/// <para>
/// Idempotent: asking for the state the item already has does nothing and records no event. Finding an item puts it in
/// <paramref name="ParentItemContainerGuid"/>, or in the container it was lost from when that still exists and is not
/// lost, or leaves it loose. A placement is checked like a move: cycles, the allow-list, and with
/// <paramref name="EnforceMaxMass"/> and <paramref name="EnforceMaxVolume"/> the capacity of the container.
/// </para>
/// <para>
/// Implements <see cref="ITransactionalCommand"/>: the containment lock and the capacity lock of the destination are held
/// until the commit.
/// </para>
/// </remarks>
public sealed record ItemSetLostCommand(
    Guid ItemGuid,
    bool IsLost,
    Guid? ParentItemContainerGuid = null,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
) : ITransactionalCommand;

public sealed class ItemSetLostCommandHandler(
    ItemService itemService,
    ActorResolver actorService,
    IItemRepository itemRepository,
    IArticleItemEventRepository articleItemEventRepository,
    IItemEventRepository itemEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemSetLostCommand>
{
    public async Task HandleAsync(ItemSetLostCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actor = await actorService.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.MarkItemLost);

        var item = await itemRepository.GetByGuidAsync(command.ItemGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(item, command.ItemGuid);

        actor.ThrowIfAccessDenied(item);

        if (command.IsLost)
        {
            if (item.Status == ItemStatus.Lost)
            {
                return;
            }

            var previousParentGuid = item.ParentItemContainerGuid;

            item.MarkLost();

            var lostAt = timeProvider.GetUtcNow();

            articleItemEventRepository.Add(ArticleItemEvent.NewItemLostEvent(item, previousParentGuid, lostAt, actor.Guid));
            itemEventRepository.Add(ItemEvent.NewLostEvent(item, previousParentGuid, lostAt, actor.Guid));

            return;
        }

        if (item.Status != ItemStatus.Lost)
        {
            return;
        }

        var destination = await ResolveDestinationAsync(item, command.ParentItemContainerGuid, actor, cancellationToken);

        if (destination is not null)
        {
            await ValidatePlacementAsync(item, destination, command, cancellationToken);
        }

        item.MarkFound(destination);

        var foundAt = timeProvider.GetUtcNow();

        articleItemEventRepository.Add(ArticleItemEvent.NewItemFoundEvent(item, foundAt, actor.Guid));
        itemEventRepository.Add(ItemEvent.NewFoundEvent(item, foundAt, actor.Guid));
    }

    // An explicit container must exist and be accessible. The container the item was lost from is only a default: when it
    // is gone, or lost itself, the item is found loose.
    private async Task<Item?> ResolveDestinationAsync(
        Item item,
        Guid? requestedGuid,
        SecurityPrincipal actor,
        CancellationToken cancellationToken)
    {
        if (requestedGuid is { } guid)
        {
            var requested = await itemRepository.GetByGuidAsync(guid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(requested, guid);

            actor.ThrowIfAccessDenied(requested);

            return requested;
        }

        if (item.LostFromContainerGuid is not { } lostFromGuid)
        {
            return null;
        }

        var lostFrom = await itemRepository.GetByGuidAsync(lostFromGuid, cancellationToken);

        if (lostFrom is null || lostFrom.Status == ItemStatus.Lost)
        {
            return null;
        }

        actor.ThrowIfAccessDenied(lostFrom);

        return lostFrom;
    }

    private async Task ValidatePlacementAsync(
        Item item,
        Item destination,
        ItemSetLostCommand command,
        CancellationToken cancellationToken)
    {
        // Only placing a container item can create a circular hierarchy, see ItemSetLocationCommandHandler.
        if (item.Article.ArticleType == ArticleType.Container && !item.IsFixed)
        {
            await itemRepository.AcquireContainmentLockAsync(cancellationToken);

            await itemService.ValidateParentItemContainerHierarchyAssignmentAsync(destination, item, cancellationToken);
        }

        await itemService.ValidateAllowedInContainerAsync(destination, item, cancellationToken);

        if (command.EnforceMaxMass || command.EnforceMaxVolume)
        {
            await itemRepository.AcquireContainerCapacityLockAsync(destination.Guid, cancellationToken);
        }

        if (command.EnforceMaxMass)
        {
            await itemService.ValidateMassCapacityAsync(
                destination, await itemService.GetPlacedMassAsync(item, cancellationToken), cancellationToken);
        }

        if (command.EnforceMaxVolume)
        {
            await itemService.ValidateVolumeCapacityAsync(destination, ItemService.GetPlacedVolume(item), cancellationToken);
        }
    }
}
