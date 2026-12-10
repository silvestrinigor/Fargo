using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Assemblies;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.Articles;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: the stock locks are held until the commit.
/// </remarks>
public sealed record ArticleDisassembleCommand(Guid ArticleGuid, ArticleDisassembleDto Disassemble, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <remarks>
/// Returns the guid of the <see cref="Assembly"/>. Whole kits only. A kit item that Fargo assembled gets its consumed
/// component items back; any other kit item (received as a finished kit, for example) gets new component items. The kit
/// item is then deleted. It is rejected when a component article is inactive, as for any new stock.
/// </remarks>
public sealed class ArticleDisassembleCommandHandler(
    ItemService itemService,
    ActorResolver actorService,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IAssemblyRepository assemblyRepository,
    IArticleItemEventRepository articleItemEventRepository,
    IItemEventRepository itemEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ArticleDisassembleCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleDisassembleCommand command, CancellationToken cancellationToken = default)
    {
        var disassemble = command.Disassemble;

        var actor = await actorService.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.AssembleArticle);

        var article = await articleRepository.GetByGuidAsync(command.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, command.ArticleGuid);

        actor.ThrowIfAccessDenied(article);

        var units = AssemblyHelper.RequireQuantity(article, disassemble.Quantity);

        var components = await AssemblyHelper.ResolveComponentsAsync(article, articleRepository, actor, cancellationToken);

        AssemblyHelper.ThrowIfComponentInactive(components);

        var source = await AssemblyHelper.ResolveContainerAsync(disassemble.SourceContainerGuid, itemRepository, actor, cancellationToken);
        var destination = await AssemblyHelper.ResolveContainerAsync(disassemble.DestinationContainerGuid, itemRepository, actor, cancellationToken);

        var now = timeProvider.GetUtcNow();

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            destination,
            components.Aggregate(ContentsMass.Zero, (sum, c) => sum + ItemService.MassOf(c.Article, c.Quantity * units)),
            components.Aggregate(ContentsVolume.Zero, (sum, c) => sum + ItemService.VolumeOf(c.Article, c.Quantity * units)),
            disassemble.EnforceMaxMass,
            disassemble.EnforceMaxVolume,
            cancellationToken);

        var assembly = Assembly.NewDisassemble(article, disassemble.Quantity, source.Guid, destination.Guid, now, actor.Guid);

        if (article.TrackingMode == ArticleTrackingMode.Event)
        {
            await DisassembleEventTrackedAsync(article, components, units, source, destination, assembly, now, actor, cancellationToken);
        }
        else
        {
            await DisassembleEntityTrackedAsync(article, components, (int)units, disassemble, source, destination, assembly, now, actor, cancellationToken);
        }

        assemblyRepository.Add(assembly);

        return assembly.Guid;
    }

    private async Task DisassembleEventTrackedAsync(
        Article article,
        IReadOnlyList<AssemblyComponent> components,
        double units,
        Item source,
        Item destination,
        Assembly assembly,
        DateTimeOffset now,
        SecurityPrincipal actor,
        CancellationToken cancellationToken)
    {
        foreach (var articleGuid in components.Select(c => c.Article.Guid).Append(article.Guid).Order())
        {
            await stockHistoryRepository.AcquireArticleStockLockAsync(articleGuid, exclusive: false, cancellationToken);
        }

        await itemRepository.AcquireArticleStockInContainerLockAsync(article.Guid, source.Guid, cancellationToken);

        var available = await itemRepository.GetEventNetQuantityAsync(article.Guid, source.Guid, cancellationToken);

        if (available + 1e-9 < units)
        {
            throw new FargoApplicationException(
                $"Container '{source.Guid}' holds {available} of article '{article.Guid}', but {units} are needed.",
                FargoErrorType.InvalidOperation);
        }

        articleItemEventRepository.Add(ArticleItemEvent.NewConsumedEvent(
            article, source, Scalar.FromAmount(units), assembly.Guid, now, actor.Guid));

        foreach (var component in components)
        {
            articleItemEventRepository.Add(ArticleItemEvent.NewProducedEvent(
                component.Article, destination, Scalar.FromAmount(component.Quantity * units), assembly.Guid, now, actor.Guid));
        }
    }

    private async Task DisassembleEntityTrackedAsync(
        Article article,
        IReadOnlyList<AssemblyComponent> components,
        int units,
        ArticleDisassembleDto disassemble,
        Item source,
        Item destination,
        Assembly assembly,
        DateTimeOffset now,
        SecurityPrincipal actor,
        CancellationToken cancellationToken)
    {
        await itemRepository.AcquireArticleStockInContainerLockAsync(article.Guid, source.Guid, cancellationToken);

        var kitItems = await PickKitItemsAsync(article, units, disassemble, source, actor, cancellationToken);

        foreach (var kitItem in kitItems)
        {
            var consumed = await itemRepository.GetConsumedComponentsAsync(kitItem.Guid, cancellationToken);

            // The kit item leaves the source; its components, restored or new, enter the destination.
            articleItemEventRepository.Add(ArticleItemEvent.NewItemConsumedEvent(
                kitItem, kitItem.ParentItemContainerGuid, assembly.Guid, now, actor.Guid));

            if (consumed.Count > 0)
            {
                foreach (var item in consumed)
                {
                    await itemService.ValidateAllowedInContainerAsync(destination, item, cancellationToken);

                    item.Restore(destination);

                    articleItemEventRepository.Add(ArticleItemEvent.NewItemProducedEvent(item, assembly.Guid, now, actor.Guid));

                    itemEventRepository.Add(ItemEvent.NewRestoredEvent(item, now, actor.Guid));
                }
            }
            else
            {
                foreach (var component in components)
                {
                    for (var i = 0; i < (int)component.Quantity; i++)
                    {
                        var item = Item.CreateItem(component.Article);

                        await itemService.ValidateAllowedInContainerAsync(destination, item, cancellationToken);

                        item.PlaceInsideContainer(destination);

                        itemRepository.Add(item);

                        articleItemEventRepository.Add(ArticleItemEvent.NewItemProducedEvent(item, assembly.Guid, now, actor.Guid));

                        itemEventRepository.Add(ItemEvent.NewCreatedEvent(item, now, actor.Guid));
                    }
                }
            }

            itemRepository.Remove(kitItem);
        }
    }

    private async Task<IReadOnlyList<Item>> PickKitItemsAsync(
        Article article,
        int units,
        ArticleDisassembleDto disassemble,
        Item source,
        SecurityPrincipal actor,
        CancellationToken cancellationToken)
    {
        if (disassemble.KitItemGuids is not { } guids)
        {
            var taken = await itemRepository.GetAssemblableItemsAsync(article.Guid, source.Guid, units, cancellationToken);

            if (taken.Count < units)
            {
                throw new FargoApplicationException(
                    $"Container '{source.Guid}' holds {taken.Count} active items of article '{article.Guid}', but {units} are needed.",
                    FargoErrorType.InvalidOperation);
            }

            return taken;
        }

        if (guids.Count != units || guids.Distinct().Count() != guids.Count)
        {
            throw new FargoApplicationException(
                $"Exactly {units} distinct kit items must be given.", FargoErrorType.InvalidOperation);
        }

        var items = new List<Item>();

        foreach (var guid in guids)
        {
            var item = await itemRepository.GetByGuidAsync(guid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(item, guid);

            actor.ThrowIfAccessDenied(item);

            if (item.ArticleGuid != article.Guid)
            {
                throw new FargoApplicationException(
                    $"Item '{guid}' is not an item of article '{article.Guid}'.", FargoErrorType.InvalidOperation);
            }

            // Only the own status counts, wherever the kit is, even inside a lost container.
            if (item.Status != ItemStatus.Active)
            {
                throw new FargoApplicationException(
                    $"Item '{guid}' is {item.Status}, so it cannot be disassembled.", FargoErrorType.InvalidOperation);
            }

            if (item.ParentItemContainerGuid != source.Guid)
            {
                throw new FargoApplicationException(
                    $"Item '{guid}' is not directly inside the source container '{source.Guid}'.", FargoErrorType.InvalidOperation);
            }

            items.Add(item);
        }

        return items;
    }
}
