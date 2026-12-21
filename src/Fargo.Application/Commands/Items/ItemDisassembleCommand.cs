using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Exceptions.Items;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.Items;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: the stock locks are held until the commit.
/// </remarks>
public sealed record ItemDisassembleCommand(ItemDisassembleDto Disassemble, Guid? IdempotencyKey = null)
    : ICommand<IReadOnlyList<Guid>>, IIdempotentCommand, ITransactionalCommand;

/// <remarks>
/// Takes one entity-tracked kit or pack item apart, in the container it sits in, and returns the guids of its
/// components. A kit item that Fargo assembled gets its consumed component items back; any other kit item (received as
/// a finished kit, for example) gets new component items. The kit item is then deleted. Event-tracked kits are
/// disassembled through the item events endpoint instead.
/// </remarks>
public sealed class ItemDisassembleCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    IStockEventRepository stockEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemDisassembleCommand, IReadOnlyList<Guid>>
{
    public async Task<IReadOnlyList<Guid>> HandleAsync(ItemDisassembleCommand command, CancellationToken cancellationToken = default)
    {
        var disassemble = command.Disassemble;

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.AssembleArticle);

        var kitItem = await itemRepository.GetByGuidAsync(disassemble.KitItemGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(kitItem, disassemble.KitItemGuid);

        actor.ThrowIfWriteAccessDenied(kitItem);

        var article = kitItem.Article;

        if (kitItem.Status != ItemStatus.Active)
        {
            throw new KitItemNotActiveFargoApplicationException(kitItem.Guid, kitItem.Status);
        }

        if (kitItem.ParentItemContainerGuid is not { } containerGuid)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.ItemNotInContainer,
                $"Kit item '{kitItem.Guid}' is not inside a container.",
                FargoErrorType.InvalidOperation);
        }

        var container = await AssemblyHelper.ResolveContainerAsync(containerGuid, itemRepository, actor, cancellationToken);

        var components = await AssemblyHelper.ResolveComponentsAsync(article, articleRepository, actor, cancellationToken);

        var now = timeProvider.GetUtcNow();

        if (AssemblyHelper.IsCrossModePack(article, components))
        {
            return await DisassembleCrossModePackAsync(kitItem, article, components[0], container, disassemble, actor, now, cancellationToken);
        }

        var consumed = await itemRepository.GetConsumedComponentsAsync(kitItem.Guid, cancellationToken);

        if (consumed.Count == 0)
        {
            // New component stock is created, so the component articles must be active, as for any new stock.
            AssemblyHelper.ThrowIfComponentInactive(components);
        }

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            container,
            AssemblyHelper.NetMass(
                components.Aggregate(ContentsMass.Zero, (sum, c) => sum + ItemService.MassOf(c.Article, c.Quantity)),
                ItemService.MassOf(article, 1)),
            AssemblyHelper.NetVolume(
                components.Aggregate(ContentsVolume.Zero, (sum, c) => sum + ItemService.VolumeOf(c.Article, c.Quantity)),
                ItemService.VolumeOf(article, 1)),
            disassemble.EnforceMaxMass,
            disassemble.EnforceMaxVolume,
            cancellationToken);

        // The kit item leaves the container; its components, restored or new, enter it. Every event of the
        // disassembly shares one correlation.
        var correlationGuid = Guid.NewGuid();

        stockEventRepository.Add(StockEvent.NewItemStockConsumedEvent(kitItem, container.Guid, correlationGuid, now, actor.Guid));

        var componentGuids = new List<Guid>();

        if (consumed.Count > 0)
        {
            foreach (var item in consumed)
            {
                await itemService.ValidateAllowedInContainerAsync(container, item, cancellationToken);

                item.Restore(container);

                itemEventRepository.Add(ItemEvent.NewRestoredEvent(item, now, actor.Guid, correlationGuid));

                stockEventRepository.Add(StockEvent.NewItemStockProducedEvent(item, container.Guid, correlationGuid, now, actor.Guid));

                componentGuids.Add(item.Guid);
            }
        }
        else
        {
            foreach (var component in components)
            {
                for (var i = 0; i < (int)component.Quantity; i++)
                {
                    var item = Item.CreateItem(component.Article);

                    await itemService.ValidateAllowedInContainerAsync(container, item, cancellationToken);

                    item.PlaceInsideContainer(container);

                    itemRepository.Add(item);

                    itemEventRepository.Add(ItemEvent.NewCreatedEvent(item, now, actor.Guid, correlationGuid));

                    stockEventRepository.Add(StockEvent.NewItemStockProducedEvent(item, container.Guid, correlationGuid, now, actor.Guid));

                    componentGuids.Add(item.Guid);
                }
            }
        }

        itemRepository.Remove(kitItem);

        return componentGuids;
    }

    /// <summary>
    /// Converts one entity-tracked pack item into event-tracked source stock: produces the pack's worth of source
    /// stock in the container and turns the pack item into a consumed item that a later assembly can restore. Returns
    /// an empty list, since event stock has no item guids.
    /// </summary>
    private async Task<IReadOnlyList<Guid>> DisassembleCrossModePackAsync(
        Item packItem,
        Article article,
        AssemblyComponent source,
        Item container,
        ItemDisassembleDto disassemble,
        ResolvedActor actor,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // New source stock is produced, so its article must be active, as for any new stock.
        AssemblyHelper.ThrowIfComponentInactive([source]);

        var unitsProduced = source.Quantity;

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            container,
            AssemblyHelper.NetMass(ItemService.MassOf(source.Article, unitsProduced), ItemService.MassOf(article, 1)),
            AssemblyHelper.NetVolume(ItemService.VolumeOf(source.Article, unitsProduced), ItemService.VolumeOf(article, 1)),
            disassemble.EnforceMaxMass,
            disassemble.EnforceMaxVolume,
            cancellationToken);

        var correlationGuid = Guid.NewGuid();

        stockEventRepository.Add(StockEvent.NewItemStockConsumedEvent(packItem, container.Guid, correlationGuid, now, actor.Guid));

        stockEventRepository.Add(StockEvent.NewStockProducedEvent(
            source.Article, container, Scalar.FromAmount(unitsProduced), correlationGuid, now, actor.Guid));

        packItem.ConsumeIntoStock();

        itemEventRepository.Add(ItemEvent.NewConsumedEvent(packItem, container.Guid, now, actor.Guid, correlationGuid));

        return [];
    }
}
