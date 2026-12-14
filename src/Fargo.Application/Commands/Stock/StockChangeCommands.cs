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
/// Adds stock of an event-tracked article to a container. Returns the guid of the event.
/// </summary>
public sealed record StockAddCommand(StockIncreaseDto Add, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <summary>
/// Records lost stock of an event-tracked article found in a container. Returns the guid of the event.
/// </summary>
public sealed record StockMarkFoundCommand(StockIncreaseDto Found, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <summary>
/// Removes stock of an event-tracked article from a container for good. Returns the guid of the event.
/// </summary>
public sealed record StockRemoveCommand(StockDecreaseDto Remove, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <summary>
/// Records stock of an event-tracked article lost in a container. It can come back with
/// <see cref="StockMarkFoundCommand"/>. Returns the guid of the event.
/// </summary>
public sealed record StockMarkLostCommand(StockDecreaseDto Lost, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

public sealed class StockAddCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IStockEventRepository stockEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<StockAddCommand, Guid>
{
    public Task<Guid> HandleAsync(StockAddCommand command, CancellationToken cancellationToken = default)
        => StockIncrease.HandleAsync(
            command.Add, ActionType.CreateItem, StockEvent.NewStockAddedEvent,
            itemService, actorRepository, articleRepository, itemRepository, stockEventRepository, stockHistoryRepository,
            currentActor, timeProvider, cancellationToken);
}

public sealed class StockMarkFoundCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IStockEventRepository stockEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<StockMarkFoundCommand, Guid>
{
    public Task<Guid> HandleAsync(StockMarkFoundCommand command, CancellationToken cancellationToken = default)
        => StockIncrease.HandleAsync(
            command.Found, ActionType.MarkItemLost, StockEvent.NewStockFoundEvent,
            itemService, actorRepository, articleRepository, itemRepository, stockEventRepository, stockHistoryRepository,
            currentActor, timeProvider, cancellationToken);
}

public sealed class StockRemoveCommandHandler(
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IStockEventRepository stockEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<StockRemoveCommand, Guid>
{
    public Task<Guid> HandleAsync(StockRemoveCommand command, CancellationToken cancellationToken = default)
        => StockDecrease.HandleAsync(
            command.Remove, ActionType.CreateItem, StockEvent.NewStockRemovedEvent,
            actorRepository, articleRepository, itemRepository, stockEventRepository, stockHistoryRepository,
            currentActor, timeProvider, cancellationToken);
}

public sealed class StockMarkLostCommandHandler(
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IStockEventRepository stockEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<StockMarkLostCommand, Guid>
{
    public Task<Guid> HandleAsync(StockMarkLostCommand command, CancellationToken cancellationToken = default)
        => StockDecrease.HandleAsync(
            command.Lost, ActionType.MarkItemLost, StockEvent.NewStockLostEvent,
            actorRepository, articleRepository, itemRepository, stockEventRepository, stockHistoryRepository,
            currentActor, timeProvider, cancellationToken);
}

internal delegate StockEvent StockEventFactory(
    Article article, Item container, UnitsNet.Scalar quantity, DateTimeOffset occurredAt, Guid actorGuid);

internal static class StockIncrease
{
    public static async Task<Guid> HandleAsync(
        StockIncreaseDto request,
        ActionType permission,
        StockEventFactory factory,
        ItemService itemService,
        IActorRepository actorRepository,
        IArticleRepository articleRepository,
        IItemRepository itemRepository,
        IStockEventRepository stockEventRepository,
        IItemStockHistoryRepository stockHistoryRepository,
        ICurrentActor currentActor,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var context = await StockCommandHelper.BeginAsync(
            request.ArticleGuid, request.OccurredAt, permission,
            actorRepository, currentActor, articleRepository, stockHistoryRepository, timeProvider, cancellationToken);

        var container = await AssemblyHelper.ResolveContainerAsync(request.ItemContainerGuid, itemRepository, context.Actor, cancellationToken);

        var stockEvent = factory(context.Article, container, request.Quantity, context.OccurredAt, context.Actor.Guid);

        await StockCommandHelper.ValidateCapacityAsync(
            itemService, itemRepository, container, context.Article, request.Quantity,
            request.EnforceMaxMass, request.EnforceMaxVolume, cancellationToken);

        stockEventRepository.Add(stockEvent);

        return stockEvent.Guid;
    }
}

internal static class StockDecrease
{
    public static async Task<Guid> HandleAsync(
        StockDecreaseDto request,
        ActionType permission,
        StockEventFactory factory,
        IActorRepository actorRepository,
        IArticleRepository articleRepository,
        IItemRepository itemRepository,
        IStockEventRepository stockEventRepository,
        IItemStockHistoryRepository stockHistoryRepository,
        ICurrentActor currentActor,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var context = await StockCommandHelper.BeginAsync(
            request.ArticleGuid, request.OccurredAt, permission,
            actorRepository, currentActor, articleRepository, stockHistoryRepository, timeProvider, cancellationToken);

        var container = await AssemblyHelper.ResolveContainerAsync(request.ItemContainerGuid, itemRepository, context.Actor, cancellationToken);

        var stockEvent = factory(context.Article, container, request.Quantity, context.OccurredAt, context.Actor.Guid);

        stockEventRepository.Add(stockEvent);

        return stockEvent.Guid;
    }
}
