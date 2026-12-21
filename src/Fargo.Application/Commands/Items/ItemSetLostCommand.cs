using Fargo.Application.Abstractions;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Items;

/// <summary>
/// Marks an item lost or found. A lost item keeps its container and position, does not count as stock, and is hidden
/// from listings by default, but it can still be moved. Finding it only changes the status back; it stays where it is.
/// </summary>
/// <remarks>
/// Idempotent: asking for the state the item already has does nothing and records no event.
/// </remarks>
public sealed record ItemSetLostCommand(
    Guid ItemGuid,
    bool IsLost
) : ICommand;

public sealed class ItemSetLostCommandHandler(
    IActorRepository actorRepository,
    IItemRepository itemRepository,
    IItemEventRepository itemEventRepository,
    IStockEventRepository stockEventRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<ItemSetLostCommand>
{
    public async Task HandleAsync(ItemSetLostCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actor = await actorRepository.ResolveCurrentActorOrThrowAsync(currentActor, cancellationToken);

        actor.ThrowIfPermissionDenied(ActionType.MarkItemLost);

        var item = await itemRepository.GetByGuidAsync(command.ItemGuid, cancellationToken);

        EntityNotFoundFargoApplicationException.ThrowIfNull(item, command.ItemGuid);

        actor.ThrowIfWriteAccessDenied(item);

        if (command.IsLost)
        {
            if (item.Status == ItemStatus.Lost)
            {
                return;
            }

            item.MarkLost();

            var lostAt = timeProvider.GetUtcNow();

            var lostCorrelation = Guid.NewGuid();

            itemEventRepository.Add(ItemEvent.NewLostEvent(item, lostAt, actor.Guid, lostCorrelation));

            if (item.ParentItemContainerGuid is { } lostIn)
            {
                stockEventRepository.Add(StockEvent.NewItemStockLostEvent(item, lostIn, lostCorrelation, lostAt, actor.Guid));
            }

            return;
        }

        if (item.Status != ItemStatus.Lost)
        {
            return;
        }

        item.MarkFound();

        var foundAt = timeProvider.GetUtcNow();

        var foundCorrelation = Guid.NewGuid();

        itemEventRepository.Add(ItemEvent.NewFoundEvent(item, foundAt, actor.Guid, foundCorrelation));

        if (item.ParentItemContainerGuid is { } foundIn)
        {
            stockEventRepository.Add(StockEvent.NewItemStockFoundEvent(item, foundIn, foundCorrelation, foundAt, actor.Guid));
        }
    }
}
