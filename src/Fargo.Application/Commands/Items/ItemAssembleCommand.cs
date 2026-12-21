using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Stock;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Exceptions.Items;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.Items;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: the stock locks are held until the commit.
/// </remarks>
public sealed record ItemAssembleCommand(ItemAssembleDto Assemble, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <remarks>
/// Builds one entity-tracked kit or pack item. For a normal kit or pack it consumes the component items named in the
/// request, all directly inside one container, and creates the kit item in that same container. For a cross-mode pack
/// (an entity-tracked pack of an event-tracked source) it instead consumes the pack's worth of source stock from a
/// container and produces one pack item there, optionally restoring a consumed pack item. Returns the pack item guid.
/// Event-tracked kits are assembled through the item events endpoint instead.
/// </remarks>
public sealed class ItemAssembleCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    IStockEventRepository stockEventRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemAssembleCommand, Guid>
{
    public async Task<Guid> HandleAsync(ItemAssembleCommand command, CancellationToken cancellationToken = default)
    {
        var assemble = command.Assemble;

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.AssembleArticle);

        var article = await articleRepository.GetByGuidAsync(assemble.KitArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, assemble.KitArticleGuid);

        actor.ThrowIfAccessDenied(article);

        if (article.TrackingMode != ArticleTrackingMode.Entity)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.AssemblyKitEventTracked,
                $"Kit '{article.Guid}' is event-tracked: assemble it through POST /article-item-events with eventType Assembled.",
                FargoErrorType.InvalidOperation);
        }

        var now = timeProvider.GetUtcNow();

        if (assemble.ProducedAt is { } producedAt && producedAt > now + ItemCreateCommandHandler.ProducedAtTolerance)
        {
            throw new ItemProducedAtInFutureFargoApplicationException(producedAt);
        }

        var components = await AssemblyHelper.ResolveComponentsAsync(article, articleRepository, actor, cancellationToken);

        if (AssemblyHelper.IsCrossModePack(article, components))
        {
            return await AssembleCrossModePackAsync(assemble, article, components[0], actor, now, cancellationToken);
        }

        var (container, picks) = await ResolveComponentItemsAsync(assemble, components, actor, cancellationToken);

        var partitions = await ResolvePartitionsAsync(assemble.PartitionsToAdd, actor, cancellationToken);

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            container,
            AssemblyHelper.NetMass(
                ItemService.MassOf(article, 1),
                components.Aggregate(ContentsMass.Zero, (sum, c) => sum + ItemService.MassOf(c.Article, c.Quantity))),
            AssemblyHelper.NetVolume(
                ItemService.VolumeOf(article, 1),
                components.Aggregate(ContentsVolume.Zero, (sum, c) => sum + ItemService.VolumeOf(c.Article, c.Quantity))),
            assemble.EnforceMaxMass,
            assemble.EnforceMaxVolume,
            cancellationToken);

        var kitItem = Item.CreateItem(article, assemble.ProducedAt);

        await itemService.ValidateAllowedInContainerAsync(container, kitItem, cancellationToken);

        kitItem.PlaceInsideContainer(container);

        foreach (var partition in partitions)
        {
            kitItem.AddPartition(partition);
        }

        itemRepository.Add(kitItem);

        // Every event of the assembly, of the items and of the container, shares one correlation.
        var correlationGuid = Guid.NewGuid();

        itemEventRepository.Add(ItemEvent.NewCreatedEvent(kitItem, now, actor.Guid, correlationGuid));

        stockEventRepository.Add(StockEvent.NewItemStockProducedEvent(kitItem, container.Guid, correlationGuid, now, actor.Guid));

        foreach (var item in picks)
        {
            item.Consume(kitItem);

            itemEventRepository.Add(ItemEvent.NewConsumedEvent(item, container.Guid, now, actor.Guid, correlationGuid));

            stockEventRepository.Add(StockEvent.NewItemStockConsumedEvent(item, container.Guid, correlationGuid, now, actor.Guid));
        }

        return kitItem.Guid;
    }

    /// <summary>
    /// Converts event-tracked source stock into one entity-tracked pack item: consumes the pack's worth of source
    /// stock from the container and produces, or restores, one pack item there, all under one correlation.
    /// </summary>
    private async Task<Guid> AssembleCrossModePackAsync(
        ItemAssembleDto assemble,
        Article article,
        AssemblyComponent source,
        ResolvedActor actor,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (assemble.ContainerGuid is not { } containerGuid)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.AssemblyStockContainerRequired,
                "Converting event stock into a pack item needs the container the stock is in.",
                FargoErrorType.InvalidOperation);
        }

        var container = await AssemblyHelper.ResolveContainerAsync(containerGuid, itemRepository, actor, cancellationToken);

        var partitions = await ResolvePartitionsAsync(assemble.PartitionsToAdd, actor, cancellationToken);

        // The source stock to consume for one pack: the pack holds this many units of its source article.
        var unitsPerPack = source.Quantity;

        await StockAssembly.RequireAvailableAsync(itemRepository, source.Article.Guid, container.Guid, unitsPerPack, cancellationToken);

        var correlationGuid = Guid.NewGuid();

        Item packItem;

        if (assemble.RestoreItemGuid is { } restoreGuid)
        {
            var existing = await itemRepository.GetByGuidAsync(restoreGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(existing, restoreGuid);

            actor.ThrowIfWriteAccessDenied(existing);

            if (existing.ArticleGuid != article.Guid || existing.Status != ItemStatus.Consumed)
            {
                throw new FargoApplicationException(
                    FargoErrorCodes.AssemblyRestoreItemMismatch,
                    $"Item '{restoreGuid}' is not a consumed pack item of article '{article.Guid}'.",
                    FargoErrorType.InvalidOperation);
            }

            await itemService.ValidateAllowedInContainerAsync(container, existing, cancellationToken);

            existing.Restore(container);

            foreach (var partition in partitions)
            {
                existing.AddPartition(partition);
            }

            itemEventRepository.Add(ItemEvent.NewRestoredEvent(existing, now, actor.Guid, correlationGuid));

            packItem = existing;
        }
        else
        {
            packItem = Item.CreateItem(article, assemble.ProducedAt);

            await itemService.ValidateAllowedInContainerAsync(container, packItem, cancellationToken);

            packItem.PlaceInsideContainer(container);

            foreach (var partition in partitions)
            {
                packItem.AddPartition(partition);
            }

            itemRepository.Add(packItem);

            itemEventRepository.Add(ItemEvent.NewCreatedEvent(packItem, now, actor.Guid, correlationGuid));
        }

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            container,
            AssemblyHelper.NetMass(ItemService.MassOf(article, 1), ItemService.MassOf(source.Article, unitsPerPack)),
            AssemblyHelper.NetVolume(ItemService.VolumeOf(article, 1), ItemService.VolumeOf(source.Article, unitsPerPack)),
            assemble.EnforceMaxMass,
            assemble.EnforceMaxVolume,
            cancellationToken);

        stockEventRepository.Add(StockEvent.NewStockConsumedEvent(
            source.Article, container, Scalar.FromAmount(unitsPerPack), correlationGuid, now, actor.Guid));

        stockEventRepository.Add(StockEvent.NewItemStockProducedEvent(packItem, container.Guid, correlationGuid, now, actor.Guid));

        return packItem.Guid;
    }

    private async Task<(Item Container, IReadOnlyList<Item> Picks)> ResolveComponentItemsAsync(
        ItemAssembleDto assemble,
        IReadOnlyList<AssemblyComponent> components,
        ResolvedActor actor,
        CancellationToken cancellationToken)
    {
        var guids = assemble.ComponentItemGuids;

        if (guids is null || guids.Count == 0)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.AssemblyNoComponentItems,
                "At least one component item is required.",
                FargoErrorType.InvalidOperation);
        }

        if (guids.Distinct().Count() != guids.Count)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.AssemblyComponentItemRepeated,
                "A component item is listed more than once.",
                FargoErrorType.InvalidOperation);
        }

        var picks = new List<Item>();
        var perArticle = new Dictionary<Guid, int>();
        Guid? containerGuid = null;

        foreach (var guid in guids)
        {
            var item = await itemRepository.GetByGuidAsync(guid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(item, guid);

            actor.ThrowIfWriteAccessDenied(item);

            if (components.All(c => c.Article.Guid != item.ArticleGuid))
            {
                throw new FargoApplicationException(
                    FargoErrorCodes.AssemblyItemNotAComponent,
                    $"Item '{guid}' is not an item of a component of the kit.",
                    FargoErrorType.InvalidOperation);
            }

            if (item.ParentItemContainerGuid is not { } parentGuid)
            {
                throw new FargoApplicationException(
                    FargoErrorCodes.ItemNotInContainer,
                    $"Item '{guid}' is not inside a container.",
                    FargoErrorType.InvalidOperation);
            }

            if (containerGuid is null)
            {
                containerGuid = parentGuid;
            }
            else if (containerGuid != parentGuid)
            {
                throw new FargoApplicationException(
                    FargoErrorCodes.AssemblyDifferentContainers,
                    "All component items must be directly inside the same container.",
                    FargoErrorType.InvalidOperation);
            }

            if (item.Article.ArticleType == ArticleType.Container
                && (await itemRepository.GetContainedItemsAsync(guid, cancellationToken)).Count > 0)
            {
                throw new FargoApplicationException(
                    FargoErrorCodes.AssemblyContainerNotEmpty,
                    $"Container item '{guid}' still has contents, so it cannot be consumed.",
                    FargoErrorType.InvalidOperation);
            }

            picks.Add(item);
            perArticle[item.ArticleGuid] = perArticle.GetValueOrDefault(item.ArticleGuid) + 1;
        }

        foreach (var component in components)
        {
            var needed = (int)component.Quantity;
            var given = perArticle.GetValueOrDefault(component.Article.Guid);

            if (given != needed)
            {
                throw new AssemblyComponentCountMismatchFargoApplicationException(component.Article.Guid, needed, given);
            }
        }

        var container = await AssemblyHelper.ResolveContainerAsync(containerGuid!.Value, itemRepository, actor, cancellationToken);

        return (container, picks);
    }

    private async Task<IReadOnlyList<Partition>> ResolvePartitionsAsync(
        IReadOnlyCollection<Guid>? partitionGuids,
        ResolvedActor actor,
        CancellationToken cancellationToken)
    {
        var partitions = new List<Partition>();

        foreach (var partitionGuid in partitionGuids ?? [])
        {
            var partition = await partitionRepository.GetByGuidAsync(partitionGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(partition, partitionGuid);

            actor.ThrowIfAccessDenied(partition);

            partitions.Add(partition);
        }

        return partitions;
    }
}
