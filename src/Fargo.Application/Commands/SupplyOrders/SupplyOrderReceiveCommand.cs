using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.SupplyOrders;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.SupplyOrders;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.SupplyOrders;

/// <remarks>
/// Runs as an <see cref="ITransactionalCommand"/>, so the stock change and the order update commit
/// atomically. A racing receive on the same order is rejected by the order's optimistic concurrency
/// token instead of double-counting.
///
/// An entity-tracked article materializes one <see cref="Item"/> per received unit, in the order's
/// receiving container, so the quantity must be a whole number. An event-tracked
/// article records a single <see cref="StockEventType.StockAdded"/> event of the receiving container, which may be fractional.
/// </remarks>
public sealed record SupplyOrderReceiveCommand(
    Guid SupplyOrderGuid,
    SupplyOrderReceiveDto Receive,
    Guid? IdempotencyKey = null
) : ITransactionalCommand, IIdempotentCommand;

public sealed class SupplyOrderReceiveCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    ISupplyOrderRepository supplyOrderRepository,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    IStockEventRepository stockEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<SupplyOrderReceiveCommand>
{
    public async Task HandleAsync(SupplyOrderReceiveCommand command, CancellationToken cancellationToken = default)
    {
        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.ReceiveSupplyOrder);

        var order = await supplyOrderRepository.GetByGuidAsync(command.SupplyOrderGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(order, command.SupplyOrderGuid);

        actor.ThrowIfWriteAccessDenied(order);

        if (command.Receive.Lines is not { Count: > 0 } receiveLines)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.SupplyOrderReceiveNoLines,
                "A receive operation must include at least one line.",
                FargoErrorType.InvalidOperation);
        }

        // The destination is fixed on the order. An order placed before a container was required can have none, and
        // event-tracked stock cannot be received outside a container.
        var container = order.ReceivingContainer
            ?? throw new FargoApplicationException(
                FargoErrorCodes.SupplyOrderNoReceivingContainer,
                "The order has no receiving container, so its stock cannot be received. Set one while the order is a draft.",
                FargoErrorType.InvalidOperation);

        if (command.Receive.EnforceMaxMass || command.Receive.EnforceMaxVolume)
        {
            // Every line goes into the same container, so it is checked once with their sum. Lines that are not on the
            // order are rejected below.
            var onOrder = receiveLines
                .Select(line => (Line: line, OrderLine: order.Lines.SingleOrDefault(l => l.ArticleGuid == line.ArticleGuid)))
                .Where(pair => pair.OrderLine is not null)
                .ToList();

            await itemRepository.AcquireContainerCapacityLockAsync(container.Guid, cancellationToken);

            if (command.Receive.EnforceMaxMass)
            {
                var received = onOrder.Aggregate(
                    ContentsMass.Zero,
                    (sum, pair) => sum + ItemService.MassOf(pair.OrderLine!.Article, pair.Line.Quantity.Value));

                await itemService.ValidateMassCapacityAsync(container, received, cancellationToken);
            }

            if (command.Receive.EnforceMaxVolume)
            {
                var received = onOrder.Aggregate(
                    ContentsVolume.Zero,
                    (sum, pair) => sum + ItemService.VolumeOf(pair.OrderLine!.Article, pair.Line.Quantity.Value));

                await itemService.ValidateVolumeCapacityAsync(container, received, cancellationToken);
            }
        }

        foreach (var receiveLine in receiveLines)
        {
            var orderLine = order.Lines.SingleOrDefault(l => l.ArticleGuid == receiveLine.ArticleGuid)
                ?? throw new FargoApplicationException(
                    FargoErrorCodes.SupplyOrderArticleNotOnOrder,
                    $"Article '{receiveLine.ArticleGuid}' is not on this order.",
                    FargoErrorType.InvalidOperation);

            var article = orderLine.Article;

            // Effect the stock change first, then register the receipt on the
            // order. Both commit in the single transaction owned by the pipeline.
            if (article.TrackingMode == ArticleTrackingMode.Entity)
            {
                ReceiveEntityTracked(article, container, receiveLine.Quantity, actor.Guid);
            }
            else
            {
                stockEventRepository.Add(
                    StockEvent.NewStockAddedEvent(article, container, receiveLine.Quantity, timeProvider.GetUtcNow(), actor.Guid));
            }

            order.RegisterReceipt(receiveLine.ArticleGuid, receiveLine.Quantity);
        }
    }

    private void ReceiveEntityTracked(Article article, Item? container, Scalar quantity, Guid actorGuid)
    {
        var units = quantity.Value;

        // Entity-tracked stock materializes one item per unit, so the quantity
        // must be a positive whole number.
        if (units <= 0 || units != Math.Floor(units))
        {
            throw new FargoApplicationException(
                FargoErrorCodes.SupplyOrderReceivedQuantityNotWhole,
                $"The received quantity for entity-tracked article '{article.Guid}' must be a positive whole number.",
                FargoErrorType.InvalidOperation);
        }

        for (var i = 0; i < (int)units; i++)
        {
            var item = Item.CreateItem(article);

            if (container is not null)
            {
                item.PlaceInsideContainer(container);
            }

            itemRepository.Add(item);
            var now = timeProvider.GetUtcNow();

            var correlationGuid = Guid.NewGuid();

            itemEventRepository.Add(ItemEvent.NewCreatedEvent(item, now, actorGuid, correlationGuid));

            if (container is not null)
            {
                stockEventRepository.Add(StockEvent.NewItemStockAddedEvent(item, container.Guid, correlationGuid, now, actorGuid));
            }
        }
    }
}
