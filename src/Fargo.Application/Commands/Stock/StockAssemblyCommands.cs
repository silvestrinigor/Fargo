using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Stock;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Events;
using UnitsNet;

namespace Fargo.Application.Commands.Stock;

/// <summary>
/// Assembles whole kits of an event-tracked kit or pack in one container: a consumed event for each component and a
/// produced event for the kit, all with one correlation. Returns the correlation guid.
/// </summary>
/// <remarks>
/// Rejected when the container holds too little of a component.
/// </remarks>
public sealed record StockAssembleCommand(StockAssemblyDto Assemble, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

/// <summary>
/// Disassembles whole kits of an event-tracked kit or pack in one container: a consumed event for the kit and a
/// produced event for each component, all with one correlation. Returns the correlation guid.
/// </summary>
/// <remarks>
/// Rejected when the container holds too few kits, or a component article is inactive.
/// </remarks>
public sealed record StockDisassembleCommand(StockAssemblyDto Disassemble, Guid? IdempotencyKey = null)
    : ICommand<Guid>, IIdempotentCommand, ITransactionalCommand;

public sealed class StockAssembleCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IStockEventRepository stockEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<StockAssembleCommand, Guid>
{
    public async Task<Guid> HandleAsync(StockAssembleCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var request = command.Assemble;

        var (context, container, components, units) = await StockAssembly.BeginAsync(
            request, actorRepository, currentActor, articleRepository, itemRepository, stockHistoryRepository,
            timeProvider, cancellationToken);

        foreach (var component in components)
        {
            await StockAssembly.RequireAvailableAsync(
                itemRepository, component.Article.Guid, container.Guid, component.Quantity * units, cancellationToken);
        }

        var correlationGuid = Guid.NewGuid();

        foreach (var component in components)
        {
            stockEventRepository.Add(StockEvent.NewStockConsumedEvent(
                component.Article, container, Scalar.FromAmount(component.Quantity * units), correlationGuid,
                context.OccurredAt, context.Actor.Guid));
        }

        stockEventRepository.Add(StockEvent.NewStockProducedEvent(
            context.Article, container, Scalar.FromAmount(units), correlationGuid, context.OccurredAt, context.Actor.Guid));

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            container,
            AssemblyHelper.NetMass(ItemService.MassOf(context.Article, units), StockAssembly.MassOf(components, units)),
            AssemblyHelper.NetVolume(ItemService.VolumeOf(context.Article, units), StockAssembly.VolumeOf(components, units)),
            request.EnforceMaxMass,
            request.EnforceMaxVolume,
            cancellationToken);

        return correlationGuid;
    }
}

public sealed class StockDisassembleCommandHandler(
    ItemService itemService,
    IActorRepository actorRepository,
    IArticleRepository articleRepository,
    IItemRepository itemRepository,
    IStockEventRepository stockEventRepository,
    IItemStockHistoryRepository stockHistoryRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider
) : ICommandHandler<StockDisassembleCommand, Guid>
{
    public async Task<Guid> HandleAsync(StockDisassembleCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var request = command.Disassemble;

        var (context, container, components, units) = await StockAssembly.BeginAsync(
            request, actorRepository, currentActor, articleRepository, itemRepository, stockHistoryRepository,
            timeProvider, cancellationToken);

        AssemblyHelper.ThrowIfComponentInactive(components);

        await StockAssembly.RequireAvailableAsync(itemRepository, context.Article.Guid, container.Guid, units, cancellationToken);

        var correlationGuid = Guid.NewGuid();

        stockEventRepository.Add(StockEvent.NewStockConsumedEvent(
            context.Article, container, Scalar.FromAmount(units), correlationGuid, context.OccurredAt, context.Actor.Guid));

        foreach (var component in components)
        {
            stockEventRepository.Add(StockEvent.NewStockProducedEvent(
                component.Article, container, Scalar.FromAmount(component.Quantity * units), correlationGuid,
                context.OccurredAt, context.Actor.Guid));
        }

        await AssemblyHelper.ValidateCapacityAsync(
            itemService,
            itemRepository,
            container,
            AssemblyHelper.NetMass(StockAssembly.MassOf(components, units), ItemService.MassOf(context.Article, units)),
            AssemblyHelper.NetVolume(StockAssembly.VolumeOf(components, units), ItemService.VolumeOf(context.Article, units)),
            request.EnforceMaxMass,
            request.EnforceMaxVolume,
            cancellationToken);

        return correlationGuid;
    }
}

internal static class StockAssembly
{
    public static async Task<(StockContext Context, Item Container, IReadOnlyList<AssemblyComponent> Components, double Units)> BeginAsync(
        StockAssemblyDto request,
        IActorRepository actorRepository,
        ICurrentActor currentActor,
        IArticleRepository articleRepository,
        IItemRepository itemRepository,
        IItemStockHistoryRepository stockHistoryRepository,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var context = await StockCommandHelper.BeginAsync(
            request.ArticleGuid, request.OccurredAt, ActionType.AssembleArticle,
            actorRepository, currentActor, articleRepository, stockHistoryRepository, timeProvider, cancellationToken);

        var container = await AssemblyHelper.ResolveContainerAsync(request.ItemContainerGuid, itemRepository, context.Actor, cancellationToken);

        var units = AssemblyHelper.RequireQuantity(context.Article, request.Quantity);

        var components = await AssemblyHelper.ResolveComponentsAsync(context.Article, articleRepository, context.Actor, cancellationToken);

        return (context, container, components, units);
    }

    // The lock serializes the check with other assemblies of the same stock in the same container, until the commit.
    public static async Task RequireAvailableAsync(
        IItemRepository itemRepository,
        Guid articleGuid,
        Guid containerGuid,
        double needed,
        CancellationToken cancellationToken)
    {
        await itemRepository.AcquireArticleStockInContainerLockAsync(articleGuid, containerGuid, cancellationToken);

        var available = await itemRepository.GetEventNetQuantityAsync(articleGuid, containerGuid, cancellationToken);

        if (available + 1e-9 < needed)
        {
            throw new FargoApplicationException(
                $"Container '{containerGuid}' holds {available} of article '{articleGuid}', but {needed} are needed.",
                FargoErrorType.InvalidOperation);
        }
    }

    public static ContentsMass MassOf(IEnumerable<AssemblyComponent> components, double units)
        => components.Aggregate(ContentsMass.Zero, (sum, c) => sum + ItemService.MassOf(c.Article, c.Quantity * units));

    public static ContentsVolume VolumeOf(IEnumerable<AssemblyComponent> components, double units)
        => components.Aggregate(ContentsVolume.Zero, (sum, c) => sum + ItemService.VolumeOf(c.Article, c.Quantity * units));
}
