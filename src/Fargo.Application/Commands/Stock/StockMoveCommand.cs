using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Dtos.Stock;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;

namespace Fargo.Application.Commands.Stock;

/// <summary>
/// Moves stock of an event-tracked article from one container to another. Returns the correlation guid that joins
/// the event of the origin and the event of the destination.
/// </summary>
/// <remarks>
/// Both events are saved together, or neither is. The actor needs access to both containers.
/// </remarks>
public sealed record StockMoveCommand(StockMoveDto Move, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

public sealed class StockMoveCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IStockEventRepository stockEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<StockMoveCommand, Guid>
{
    public async Task<Guid> HandleAsync(StockMoveCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var move = command.Move;

        var context = await StockCommandHelper.BeginAsync(
            move.ArticleGuid, move.OccurredAt, ActionType.CreateItem,
            actorRepository, currentActor, articleRepository, stockHistoryRepository, timeProvider, cancellationToken);

        var from = await AssemblyHelper.ResolveContainerAsync(move.FromItemContainerGuid, itemRepository, context.Actor, cancellationToken);

        var to = await AssemblyHelper.ResolveContainerAsync(move.ToItemContainerGuid, itemRepository, context.Actor, cancellationToken);

        var (origin, destination) = StockEvent.NewStockMovedEvents(
            context.Article, from, to, move.Quantity, context.OccurredAt, context.Actor.Guid);

        await StockCommandHelper.ValidateCapacityAsync(
            itemService, itemRepository, to, context.Article, move.Quantity,
            move.EnforceMaxMass, move.EnforceMaxVolume, cancellationToken);

        stockEventRepository.Add(origin);

        stockEventRepository.Add(destination);

        return origin.CorrelationGuid!.Value;
    }
}
