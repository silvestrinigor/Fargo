using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Application.Exceptions.Items;

namespace Fargo.Application.Commands.Items;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: with <see cref="ItemCreateDto.EnforceMaxMass"/>, the capacity lock of
/// the container is held until the commit.
/// </remarks>
public sealed record ItemCreateCommand(ItemCreateDto Create, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

public sealed class ItemCreateCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    IStockEventRepository stockEventRepository,
    IArticleRepository articleRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemCreateCommand, Guid>
{
    /// <summary>
    /// How far ahead of the server clock a production date may be.
    /// </summary>
    public static readonly TimeSpan ProducedAtTolerance = TimeSpan.FromMinutes(5);

    public async Task<Guid> HandleAsync(ItemCreateCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.CreateItem);

        var article = await articleRepository.GetByGuidAsync(command.Create.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, command.Create.ArticleGuid);

        actor.ThrowIfAccessDenied(article);

        // Event-tracked articles do not materialize item rows; their stock is
        // recorded through item events instead (see the item events resource).
        var now = timeProvider.GetUtcNow();

        if (command.Create is { ProducedNow: true, ProducedAt: not null })
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ItemProducedAtAmbiguous,
                "Give either producedAt or producedNow, not both: producedNow means the unit was produced when the item is created.",
                FargoErrorType.InvalidOperation);
        }

        var producedAtOfItem = command.Create.ProducedNow ? now : command.Create.ProducedAt;

        // A unit cannot have been produced later than now. A little room covers clocks that disagree.
        if (producedAtOfItem is { } producedAt && producedAt > now + ProducedAtTolerance)
        {
            throw new ItemProducedAtInFutureFargoApplicationException(producedAt);
        }

        var item = Item.CreateItem(article, producedAtOfItem);

        if (!string.IsNullOrWhiteSpace(command.Create.Name))
        {
            item.SetName(command.Create.Name);
        }

        if (command.Create.Description is { } description)
        {
            item.SetDescription(description);
        }

        if (command.Create.ParentItemContainerGuid is { } parentItemContainerGuid)
        {
            var parentItemContainer = await itemRepository.GetByGuidAsync(parentItemContainerGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(parentItemContainer, parentItemContainerGuid);

            actor.ThrowIfAccessDenied(parentItemContainer);

            await itemService.ValidateAllowedInContainerAsync(parentItemContainer, item, cancellationToken);

            if (command.Create.EnforceMaxMass || command.Create.EnforceMaxVolume)
            {
                await itemRepository.AcquireContainerCapacityLockAsync(parentItemContainer.Guid, cancellationToken);
            }

            if (command.Create.EnforceMaxMass)
            {
                await itemService.ValidateMassCapacityAsync(
                    parentItemContainer, ItemService.MassOf(article, 1), cancellationToken);
            }

            if (command.Create.EnforceMaxVolume)
            {
                await itemService.ValidateVolumeCapacityAsync(
                    parentItemContainer, ItemService.VolumeOf(article, 1), cancellationToken);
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
        else
        {
            foreach (var defaultPartition in await actor.ResolveDefaultPartitionsAsync(partitionRepository, cancellationToken))
            {
                item.AddPartition(defaultPartition);
            }
        }

        itemRepository.Add(item);

        var correlationGuid = Guid.NewGuid();

        itemEventRepository.Add(ItemEvent.NewCreatedEvent(item, now, actor.Guid, correlationGuid));

        if (item.ParentItemContainerGuid is { } containerGuid)
        {
            stockEventRepository.Add(StockEvent.NewItemStockAddedEvent(item, containerGuid, correlationGuid, now, actor.Guid));
        }

        return item.Guid;
    }
}
