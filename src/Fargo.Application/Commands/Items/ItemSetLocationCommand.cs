using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: the handler takes a containment advisory lock on
/// the move path that must be held until commit. Placing an item in the container it is already in
/// does nothing and records no movement. With <paramref name="EnforceMaxMass"/>, the move is rejected when the
/// destination would exceed its maximum mass; a moved container weighs its own mass plus everything inside it. With
/// <paramref name="EnforceMaxVolume"/>, it is rejected when the destination would exceed its maximum volume; a moved
/// container takes its own volume only.
/// </remarks>
public sealed record ItemSetLocationCommand(
    Guid ItemGuid,
    Guid ParentItemContainerGuid,
    bool EnforceMaxMass = false,
    bool EnforceMaxVolume = false
) : ITransactionalCommand;

public sealed class ItemSetLocationCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IItemRepository itemRepository,
    IArticleItemEventRepository articleItemEventRepository,
    IItemEventRepository itemEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemSetLocationCommand>
{
    // This handler's command implements ITransactionalCommand, so the registration
    // layer wraps it in the transactional unit-of-work decorator: its whole body runs
    // inside one explicit transaction that the decorator commits once on success. It
    // must therefore NOT open its own transaction; it simply acquires the containment
    // advisory lock on the move path, and the ambient transaction keeps that lock
    // held until the decorator commits.
    public async Task HandleAsync(ItemSetLocationCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.MoveItem);

        var item = await itemRepository.GetByGuidAsync(command.ItemGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(item, command.ItemGuid);

        actor.ThrowIfAccessDenied(item);

        if (item.ParentItemContainerGuid == command.ParentItemContainerGuid)
        {
            return;
        }

        var parentItemContainer = await itemRepository.GetByGuidAsync(command.ParentItemContainerGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(parentItemContainer, command.ParentItemContainerGuid);

        actor.ThrowIfAccessDenied(parentItemContainer);

        // Only moving a CONTAINER item can create a circular containment
        // hierarchy: a non-container item has no descendants, so it can never
        // contain its destination. And a fixed item cannot be moved at all
        // (PlaceInsideContainer rejects it), so there is nothing to protect.
        // Restricting the lock + cycle check to the non-fixed container case
        // keeps the heavy leaf-item move path lock-free. The lock is the single
        // global containment lock, held until the decorator's transaction
        // commits, so concurrent container moves cannot race the cycle check.
        var requiresCycleProtection =
            item.Article.ArticleType == ArticleType.Container && !item.IsFixed;

        if (requiresCycleProtection)
        {
            await itemRepository.AcquireContainmentLockAsync(cancellationToken);

            await itemService.ValidateParentItemContainerHierarchyAssignmentAsync(parentItemContainer, item, cancellationToken);
        }

        await itemService.ValidateAllowedInContainerAsync(parentItemContainer, item, cancellationToken);

        if (command.EnforceMaxMass || command.EnforceMaxVolume)
        {
            await itemRepository.AcquireContainerCapacityLockAsync(parentItemContainer.Guid, cancellationToken);
        }

        if (command.EnforceMaxMass)
        {
            await itemService.ValidateMassCapacityAsync(
                parentItemContainer, await itemService.GetPlacedMassAsync(item, cancellationToken), cancellationToken);
        }

        if (command.EnforceMaxVolume)
        {
            await itemService.ValidateVolumeCapacityAsync(
                parentItemContainer, ItemService.GetPlacedVolume(item), cancellationToken);
        }

        var previousParentGuid = item.ParentItemContainerGuid;

        item.PlaceInsideContainer(parentItemContainer);

        var now = timeProvider.GetUtcNow();

        // A lost item already left active stock when it was marked lost, so moving it records only the item history,
        // not a stock movement that would double-count it.
        if (item.Status != ItemStatus.Lost)
        {
            articleItemEventRepository.Add(ArticleItemEvent.NewItemMovedEvent(item, previousParentGuid, now, actor.Guid));
        }

        itemEventRepository.Add(ItemEvent.NewMovedEvent(item, previousParentGuid, now, actor.Guid));
    }
}
