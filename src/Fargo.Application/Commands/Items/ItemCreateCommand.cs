using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: with <see cref="ItemCreateDto.EnforceMaxMass"/>, the capacity lock of
/// the container is held until the commit.
/// </remarks>
public sealed record ItemCreateCommand(ItemCreateDto Create, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

public sealed class ItemCreateCommandHandler(
    ItemService itemService,
    ActorResolver actorService,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    IArticleRepository articleRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemCreateCommand, Guid>
{
    public async Task<Guid> HandleAsync(ItemCreateCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorService.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateItem);

        var article = await articleRepository.GetByGuidAsync(command.Create.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, command.Create.ArticleGuid);

        actor.ThrowIfAccessDenied(article);

        // Event-tracked articles do not materialize item rows; their stock is
        // recorded through item events instead (see the item events resource).
        var item = Item.CreateItem(article);

        if (command.Create.ParentItemContainerGuid is { } parentItemContainerGuid)
        {
            var parentItemContainer = await itemRepository.GetByGuidAsync(parentItemContainerGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(parentItemContainer, parentItemContainerGuid);

            actor.ThrowIfAccessDenied(parentItemContainer);

            await itemService.ValidateAllowedInContainerAsync(parentItemContainer, item, cancellationToken);

            if (command.Create.EnforceMaxMass || command.Create.EnforceMaxArea)
            {
                await itemRepository.AcquireContainerCapacityLockAsync(parentItemContainer.Guid, cancellationToken);
            }

            if (command.Create.EnforceMaxMass)
            {
                await itemService.ValidateMassCapacityAsync(
                    parentItemContainer, ItemService.MassOf(article, 1), cancellationToken);
            }

            if (command.Create.EnforceMaxArea)
            {
                await itemService.ValidateAreaCapacityAsync(
                    parentItemContainer, ItemService.AreaOf(article, 1), cancellationToken);
            }

            item.PlaceInsideContainer(parentItemContainer);
        }

        if (command.Create.PartitionsToAdd is { Count: > 0 } partitionGuids)
        {
            foreach (var partitionGuid in partitionGuids)
            {
                var partition = await partitionRepository.GetByGuidAsync(partitionGuid, cancellationToken);

                EntityNotFoundFargoApplicationException.ThrowIfNull(partition, partitionGuid);

                actor.ThrowIfAccessDenied(partition);

                item.AddPartition(partition);
            }
        }

        itemRepository.Add(item);
        itemEventRepository.Add(ItemEvent.NewItemCreatedEvent(item, timeProvider.GetUtcNow(), actor.Guid));

        return item.Guid;
    }
}
