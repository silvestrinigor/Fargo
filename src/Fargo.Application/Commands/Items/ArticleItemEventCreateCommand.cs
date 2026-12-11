using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Items;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.Items;

/// <remarks>
/// Implements <see cref="ITransactionalCommand"/>: the shared stock lock of the article is held until the commit, so a
/// retention run cannot compact the article between the horizon check and the insert.
/// </remarks>
public sealed record ArticleItemEventCreateCommand(ArticleItemEventCreateDto Create, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <remarks>
/// Only valid for an event-tracked article; entity-tracked articles record stock through their
/// individual <see cref="Item"/> instances. The event cannot be dated before the stock history horizon of the article,
/// the cutoff of its latest compaction, because those events were replaced by opening balances.
/// </remarks>
public sealed class ArticleItemEventCreateCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IArticleItemEventRepository itemEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ArticleItemEventCreateCommand, Guid>
{
    public async Task<Guid> HandleAsync(ArticleItemEventCreateCommand command, CancellationToken cancellationToken = default)
    {
        var create = command.Create;

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        // Losing and finding stock is an inventory adjustment, and assembling a kit its own operation, each with its own permission.
        actor.ThrowIfPermissionDenied(create.EventType switch
        {
            ArticleItemEventType.Lost or ArticleItemEventType.Found => ActionType.MarkItemLost,
            ArticleItemEventType.Assembled or ArticleItemEventType.Disassembled => ActionType.AssembleArticle,
            _ => ActionType.CreateItem,
        });

        var article = await articleRepository.GetByGuidAsync(create.ArticleGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(article, create.ArticleGuid);

        actor.ThrowIfAccessDenied(article);

        var occurredAt = create.OccurredAt ?? timeProvider.GetUtcNow();

        // Shared: stock writers do not wait for each other, only for a compaction of the same article. The horizon is
        // read after the lock, so a compaction that committed first is seen.
        await stockHistoryRepository.AcquireArticleStockLockAsync(article.Guid, exclusive: false, cancellationToken);

        if (await stockHistoryRepository.GetHorizonAsync(article.Guid, cancellationToken) is { } horizon && occurredAt < horizon)
        {
            throw new FargoApplicationException(
                $"The event cannot be dated before {horizon:O}, the stock history horizon of article '{article.Guid}': "
                + "older stock events were compacted into opening balances by event retention.",
                FargoErrorType.InvalidOperation);
        }

        // Assembling and disassembling a kit expand into several consumed and produced events in one container.
        if (create.EventType is ArticleItemEventType.Assembled or ArticleItemEventType.Disassembled)
        {
            return await ExpandAssemblyAsync(create, article, actor, occurredAt, cancellationToken);
        }

        // Event-tracked stock always lives in a container: a creation or a found event needs a destination, a deletion or a
        // lost event an origin, and a movement both. Other domain invariants (event-tracked article, positive quantity, container
        // types) are enforced by the factories.
        var itemEvent = create.EventType switch
        {
            ArticleItemEventType.Moved => ArticleItemEvent.NewMovedEvent(
                article,
                await ResolveRequiredContainerAsync(create.FromItemContainerGuid, "fromItemContainerGuid", create.EventType, actor, cancellationToken),
                await ResolveRequiredContainerAsync(create.ToItemContainerGuid, "toItemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ArticleItemEventType.Added => ArticleItemEvent.NewAddedEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ArticleItemEventType.Removed => ArticleItemEvent.NewRemovedEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ArticleItemEventType.Lost => ArticleItemEvent.NewLostEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            ArticleItemEventType.Found => ArticleItemEvent.NewFoundEvent(
                article,
                await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken),
                create.Quantity,
                occurredAt,
                actor.Guid),
            _ => throw new FargoCoreException(
                $"Unsupported item event type '{create.EventType}'.", FargoErrorType.InvalidOperation),
        };

        // Stock that enters a container (a creation or a movement) can be checked against the container's maximum mass and
        // maximum volume.
        if ((create.EnforceMaxMass || create.EnforceMaxVolume) && itemEvent.ToItemContainerGuid is { } destinationGuid)
        {
            var destination = await itemRepository.GetByGuidAsync(destinationGuid, cancellationToken);

            EntityNotFoundFargoApplicationException.ThrowIfNull(destination, destinationGuid);

            await itemRepository.AcquireContainerCapacityLockAsync(destinationGuid, cancellationToken);

            if (create.EnforceMaxMass)
            {
                await itemService.ValidateMassCapacityAsync(
                    destination, ItemService.MassOf(article, create.Quantity.Value), cancellationToken);
            }

            if (create.EnforceMaxVolume)
            {
                await itemService.ValidateVolumeCapacityAsync(
                    destination, ItemService.VolumeOf(article, create.Quantity.Value), cancellationToken);
            }
        }

        itemEventRepository.Add(itemEvent);

        return itemEvent.Guid;
    }

    private async Task<Guid> ExpandAssemblyAsync(
        ArticleItemEventCreateDto create,
        Article article,
        ResolvedActor actor,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        if (create.FromItemContainerGuid is not null || create.ToItemContainerGuid is not null)
        {
            throw new FargoApplicationException(
                $"A {create.EventType} event uses only 'itemContainerGuid'; it has no origin or destination.",
                FargoErrorType.InvalidOperation);
        }

        if (article.TrackingMode != ArticleTrackingMode.Event)
        {
            throw new FargoApplicationException(
                $"Kit '{article.Guid}' is entity-tracked: {(create.EventType == ArticleItemEventType.Assembled ? "assemble" : "disassemble")} it through "
                + $"POST /items/{(create.EventType == ArticleItemEventType.Assembled ? "assemble" : "disassemble")}.",
                FargoErrorType.InvalidOperation);
        }

        var container = await ResolveRequiredContainerAsync(create.ItemContainerGuid, "itemContainerGuid", create.EventType, actor, cancellationToken);

        var units = AssemblyHelper.RequireQuantity(article, create.Quantity);

        var components = await AssemblyHelper.ResolveComponentsAsync(article, articleRepository, actor, cancellationToken);

        return create.EventType == ArticleItemEventType.Assembled
            ? await AssembleEventStockAsync(create, article, components, units, container, occurredAt, actor, cancellationToken)
            : await DisassembleEventStockAsync(create, article, components, units, container, occurredAt, actor, cancellationToken);
    }

    private async Task<Guid> AssembleEventStockAsync(
        ArticleItemEventCreateDto create,
        Article article,
        IReadOnlyList<AssemblyComponent> components,
        double units,
        Item container,
        DateTimeOffset occurredAt,
        ResolvedActor actor,
        CancellationToken cancellationToken)
    {
        foreach (var component in components)
        {
            await itemRepository.AcquireArticleStockInContainerLockAsync(component.Article.Guid, container.Guid, cancellationToken);

            var needed = component.Quantity * units;
            var available = await itemRepository.GetEventNetQuantityAsync(component.Article.Guid, container.Guid, cancellationToken);

            if (available + 1e-9 < needed)
            {
                throw new FargoApplicationException(
                    $"Container '{container.Guid}' holds {available} of component '{component.Article.Guid}', but {needed} are needed.",
                    FargoErrorType.InvalidOperation);
            }
        }

        foreach (var component in components)
        {
            itemEventRepository.Add(ArticleItemEvent.NewConsumedEvent(
                component.Article, container, Scalar.FromAmount(component.Quantity * units), occurredAt, actor.Guid));
        }

        var produced = ArticleItemEvent.NewProducedEvent(article, container, Scalar.FromAmount(units), occurredAt, actor.Guid);

        itemEventRepository.Add(produced);

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            container,
            AssemblyHelper.NetMass(
                ItemService.MassOf(article, units),
                components.Aggregate(ContentsMass.Zero, (sum, c) => sum + ItemService.MassOf(c.Article, c.Quantity * units))),
            AssemblyHelper.NetVolume(
                ItemService.VolumeOf(article, units),
                components.Aggregate(ContentsVolume.Zero, (sum, c) => sum + ItemService.VolumeOf(c.Article, c.Quantity * units))),
            create.EnforceMaxMass,
            create.EnforceMaxVolume,
            cancellationToken);

        return produced.Guid;
    }

    private async Task<Guid> DisassembleEventStockAsync(
        ArticleItemEventCreateDto create,
        Article article,
        IReadOnlyList<AssemblyComponent> components,
        double units,
        Item container,
        DateTimeOffset occurredAt,
        ResolvedActor actor,
        CancellationToken cancellationToken)
    {
        AssemblyHelper.ThrowIfComponentInactive(components);

        await itemRepository.AcquireArticleStockInContainerLockAsync(article.Guid, container.Guid, cancellationToken);

        var available = await itemRepository.GetEventNetQuantityAsync(article.Guid, container.Guid, cancellationToken);

        if (available + 1e-9 < units)
        {
            throw new FargoApplicationException(
                $"Container '{container.Guid}' holds {available} of kit '{article.Guid}', but {units} are needed.",
                FargoErrorType.InvalidOperation);
        }

        var consumed = ArticleItemEvent.NewConsumedEvent(article, container, Scalar.FromAmount(units), occurredAt, actor.Guid);

        itemEventRepository.Add(consumed);

        foreach (var component in components)
        {
            itemEventRepository.Add(ArticleItemEvent.NewProducedEvent(
                component.Article, container, Scalar.FromAmount(component.Quantity * units), occurredAt, actor.Guid));
        }

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            container,
            AssemblyHelper.NetMass(
                components.Aggregate(ContentsMass.Zero, (sum, c) => sum + ItemService.MassOf(c.Article, c.Quantity * units)),
                ItemService.MassOf(article, units)),
            AssemblyHelper.NetVolume(
                components.Aggregate(ContentsVolume.Zero, (sum, c) => sum + ItemService.VolumeOf(c.Article, c.Quantity * units)),
                ItemService.VolumeOf(article, units)),
            create.EnforceMaxMass,
            create.EnforceMaxVolume,
            cancellationToken);

        return consumed.Guid;
    }

    private async Task<Item> ResolveRequiredContainerAsync(
        Guid? containerGuid,
        string fieldName,
        ArticleItemEventType eventType,
        ResolvedActor actor,
        CancellationToken cancellationToken)
    {
        if (containerGuid is not { } guid)
        {
            throw new FargoApplicationException(
                $"A {eventType} event needs '{fieldName}': event-tracked stock must be inside a container.",
                FargoErrorType.InvalidOperation);
        }

        var container = await itemRepository.GetByGuidAsync(guid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(container, guid);

        actor.ThrowIfAccessDenied(container);

        return container;
    }
}
