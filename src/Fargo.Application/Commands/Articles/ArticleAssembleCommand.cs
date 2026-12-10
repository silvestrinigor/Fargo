using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Assemblies;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Assemblies;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.Articles;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: the stock locks are held until the commit.
/// </remarks>
public sealed record ArticleAssembleCommand(Guid ArticleGuid, ArticleAssembleDto Assemble, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <remarks>
/// Returns the guid of the <see cref="Assembly"/>. The event time is always the current time, so the retention cutoff
/// is never crossed. An event-tracked kit is checked against the net stock of each component in the source container;
/// an entity-tracked kit consumes component items into new kit items.
/// </remarks>
public sealed class ArticleAssembleCommandHandler(
    ItemService itemService,
    ActorResolver actorService,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IAssemblyRepository assemblyRepository,
    IArticleItemEventRepository articleItemEventRepository,
    IItemEventRepository itemEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    IPartitionRepository partitionRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ArticleAssembleCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleAssembleCommand command, CancellationToken cancellationToken = default)
    {
        var assemble = command.Assemble;

        var actor = await actorService.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.AssembleArticle);

        var article = await articleRepository.GetByGuidAsync(command.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, command.ArticleGuid);

        actor.ThrowIfAccessDenied(article);

        var units = AssemblyHelper.RequireQuantity(article, assemble.Quantity);

        var components = await AssemblyHelper.ResolveComponentsAsync(article, articleRepository, actor, cancellationToken);

        var source = await AssemblyHelper.ResolveContainerAsync(assemble.SourceContainerGuid, itemRepository, actor, cancellationToken);
        var destination = await AssemblyHelper.ResolveContainerAsync(assemble.DestinationContainerGuid, itemRepository, actor, cancellationToken);

        var now = timeProvider.GetUtcNow();

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            destination,
            ItemService.MassOf(article, units),
            ItemService.VolumeOf(article, units),
            assemble.EnforceMaxMass,
            assemble.EnforceMaxVolume,
            cancellationToken);

        var assembly = Assembly.NewAssemble(article, assemble.Quantity, source.Guid, destination.Guid, now, actor.Guid);

        if (article.TrackingMode == ArticleTrackingMode.Event)
        {
            await AssembleEventTrackedAsync(article, components, units, source, destination, assembly, now, actor, cancellationToken);
        }
        else
        {
            await AssembleEntityTrackedAsync(article, components, (int)units, assemble, source, destination, assembly, now, actor, cancellationToken);
        }

        assemblyRepository.Add(assembly);

        return assembly.Guid;
    }

    private async Task AssembleEventTrackedAsync(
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
        // Sorted by guid so two assemblies that share articles take the locks in the same order.
        foreach (var articleGuid in components.Select(c => c.Article.Guid).Append(article.Guid).Order())
        {
            await stockHistoryRepository.AcquireArticleStockLockAsync(articleGuid, exclusive: false, cancellationToken);
        }

        foreach (var component in components)
        {
            await itemRepository.AcquireArticleStockInContainerLockAsync(component.Article.Guid, source.Guid, cancellationToken);

            var needed = component.Quantity * units;
            var available = await itemRepository.GetEventNetQuantityAsync(component.Article.Guid, source.Guid, cancellationToken);

            if (available + 1e-9 < needed)
            {
                throw new FargoApplicationException(
                    $"Container '{source.Guid}' holds {available} of component '{component.Article.Guid}', but {needed} are needed.",
                    FargoErrorType.InvalidOperation);
            }
        }

        foreach (var component in components)
        {
            articleItemEventRepository.Add(ArticleItemEvent.NewConsumedEvent(
                component.Article, source, Scalar.FromAmount(component.Quantity * units), assembly.Guid, now, actor.Guid));
        }

        articleItemEventRepository.Add(ArticleItemEvent.NewProducedEvent(
            article, destination, Scalar.FromAmount(units), assembly.Guid, now, actor.Guid));
    }

    private async Task AssembleEntityTrackedAsync(
        Article article,
        IReadOnlyList<AssemblyComponent> components,
        int units,
        ArticleAssembleDto assemble,
        Item source,
        Item destination,
        Assembly assembly,
        DateTimeOffset now,
        SecurityPrincipal actor,
        CancellationToken cancellationToken)
    {
        if (assemble.ProducedAt is { } producedAt && producedAt > now + ItemCreateCommandHandler.ProducedAtTolerance)
        {
            throw new FargoApplicationException(
                $"The production date {producedAt:O} is in the future.", FargoErrorType.InvalidOperation);
        }

        var partitions = new List<Partition>();

        foreach (var partitionGuid in assemble.PartitionsToAdd ?? [])
        {
            var partition = await partitionRepository.GetByGuidAsync(partitionGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(partition, partitionGuid);

            actor.ThrowIfAccessDenied(partition);

            partitions.Add(partition);
        }

        // One list of component items per component, in the order the units take them.
        var picks = await PickComponentItemsAsync(components, units, assemble, source, actor, cancellationToken);

        for (var unit = 0; unit < units; unit++)
        {
            var kitItem = Item.CreateItem(article, assemble.ProducedAt);

            await itemService.ValidateAllowedInContainerAsync(destination, kitItem, cancellationToken);

            kitItem.PlaceInsideContainer(destination);

            foreach (var partition in partitions)
            {
                kitItem.AddPartition(partition);
            }

            itemRepository.Add(kitItem);

            articleItemEventRepository.Add(ArticleItemEvent.NewItemProducedEvent(kitItem, assembly.Guid, now, actor.Guid));

            itemEventRepository.Add(ItemEvent.NewCreatedEvent(kitItem, now, actor.Guid));

            foreach (var component in components)
            {
                var perUnit = (int)component.Quantity;

                foreach (var item in picks[component.Article.Guid].Skip(unit * perUnit).Take(perUnit))
                {
                    item.Consume(kitItem);

                    articleItemEventRepository.Add(ArticleItemEvent.NewItemConsumedEvent(item, source.Guid, assembly.Guid, now, actor.Guid));

                    itemEventRepository.Add(ItemEvent.NewConsumedEvent(item, source.Guid, now, actor.Guid));
                }
            }
        }
    }

    private async Task<Dictionary<Guid, List<Item>>> PickComponentItemsAsync(
        IReadOnlyList<AssemblyComponent> components,
        int units,
        ArticleAssembleDto assemble,
        Item source,
        SecurityPrincipal actor,
        CancellationToken cancellationToken)
    {
        var picks = new Dictionary<Guid, List<Item>>();

        if (assemble.ComponentItemGuids is { } explicitGuids)
        {
            if (explicitGuids.Distinct().Count() != explicitGuids.Count)
            {
                throw new FargoApplicationException("An item is listed more than once.", FargoErrorType.InvalidOperation);
            }

            foreach (var guid in explicitGuids)
            {
                var item = await itemRepository.GetByGuidAsync(guid, cancellationToken);

                EntityNotFoundFargoApplicationException.ThrowIfNull(item, guid);

                actor.ThrowIfAccessDenied(item);

                if (item.ParentItemContainerGuid != source.Guid)
                {
                    throw new FargoApplicationException(
                        $"Item '{guid}' is not directly inside the source container '{source.Guid}'.", FargoErrorType.InvalidOperation);
                }

                if (item.Article.ArticleType == ArticleType.Container
                    && (await itemRepository.GetContainedItemsAsync(guid, cancellationToken)).Count > 0)
                {
                    throw new FargoApplicationException(
                        $"Container item '{guid}' still has contents, so it cannot be consumed.", FargoErrorType.InvalidOperation);
                }

                if (!components.Any(c => c.Article.Guid == item.ArticleGuid))
                {
                    throw new FargoApplicationException(
                        $"Item '{guid}' is not an item of a component of the kit.", FargoErrorType.InvalidOperation);
                }

                if (!picks.TryGetValue(item.ArticleGuid, out var list))
                {
                    picks[item.ArticleGuid] = list = [];
                }

                list.Add(item);
            }
        }

        foreach (var component in components)
        {
            var needed = (int)component.Quantity * units;

            if (assemble.ComponentItemGuids is not null)
            {
                var given = picks.GetValueOrDefault(component.Article.Guid)?.Count ?? 0;

                if (given != needed)
                {
                    throw new FargoApplicationException(
                        $"Component '{component.Article.Guid}' needs {needed} items, but {given} were given.", FargoErrorType.InvalidOperation);
                }

                continue;
            }

            await itemRepository.AcquireArticleStockInContainerLockAsync(component.Article.Guid, source.Guid, cancellationToken);

            var taken = await itemRepository.GetAssemblableItemsAsync(component.Article.Guid, source.Guid, needed, cancellationToken);

            if (taken.Count < needed)
            {
                throw new FargoApplicationException(
                    $"Container '{source.Guid}' holds {taken.Count} available items of component '{component.Article.Guid}', but {needed} are needed.",
                    FargoErrorType.InvalidOperation);
            }

            picks[component.Article.Guid] = [.. taken];
        }

        return picks;
    }
}
