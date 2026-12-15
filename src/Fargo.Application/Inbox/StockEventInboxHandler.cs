using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Commands.Stock;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Dtos.Stock;
using Fargo.Core.Common;
using UnitsNet;

namespace Fargo.Application.Inbox;

/// <summary>
/// Applies a stock message that adds or finds stock, with the message id as the idempotency key.
/// </summary>
public sealed class StockIncreaseInboxHandler<TCommand>(
    ICommandHandler<TCommand, Guid> handler,
    Func<StockIncreaseDto, Guid, TCommand> toCommand) : IInboxMessageHandler<InboxStockEventPayload>
    where TCommand : ICommand<Guid>
{
    public async Task HandleAsync(Guid messageId, InboxStockEventPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var request = new StockIncreaseDto(
            payload.ArticleGuid,
            InboxStock.RequireContainer(payload),
            InboxStock.Quantity(payload),
            payload.OccurredAt,
            payload.EnforceMaxMass,
            payload.EnforceMaxVolume);

        await handler.HandleAsync(toCommand(request, messageId), cancellationToken);
    }
}

/// <summary>
/// Applies a stock message that removes or loses stock, with the message id as the idempotency key.
/// </summary>
public sealed class StockDecreaseInboxHandler<TCommand>(
    ICommandHandler<TCommand, Guid> handler,
    Func<StockDecreaseDto, Guid, TCommand> toCommand) : IInboxMessageHandler<InboxStockEventPayload>
    where TCommand : ICommand<Guid>
{
    public async Task HandleAsync(Guid messageId, InboxStockEventPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var request = new StockDecreaseDto(
            payload.ArticleGuid,
            InboxStock.RequireContainer(payload),
            InboxStock.Quantity(payload),
            payload.OccurredAt);

        await handler.HandleAsync(toCommand(request, messageId), cancellationToken);
    }
}

/// <summary>
/// Applies a stock move message, with the message id as the idempotency key.
/// </summary>
public sealed class StockMoveInboxHandler(ICommandHandler<StockMoveCommand, Guid> handler)
    : IInboxMessageHandler<InboxStockEventPayload>
{
    public async Task HandleAsync(Guid messageId, InboxStockEventPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        if (payload.FromItemContainerGuid is not { } from || payload.ToItemContainerGuid is not { } to)
        {
            throw new FargoApplicationException(
                FargoErrorCodes.StockMoveContainersRequired,
                "A stock move needs 'fromItemContainerGuid' and 'toItemContainerGuid'.",
                FargoErrorType.InvalidOperation);
        }

        var request = new StockMoveDto(
            payload.ArticleGuid,
            from,
            to,
            InboxStock.Quantity(payload),
            payload.OccurredAt,
            payload.EnforceMaxMass,
            payload.EnforceMaxVolume);

        await handler.HandleAsync(new StockMoveCommand(request, messageId), cancellationToken);
    }
}

internal static class InboxStock
{
    public static Guid RequireContainer(InboxStockEventPayload payload)
        => payload.ItemContainerGuid ?? throw new FargoApplicationException(
            FargoErrorCodes.StockContainerRequired,
            "The stock message needs 'itemContainerGuid': event-tracked stock must be inside a container.",
            FargoErrorType.InvalidOperation);

    public static Scalar Quantity(InboxStockEventPayload payload)
        => Scalar.From(payload.Quantity, UnitsNet.Units.ScalarUnit.Amount);
}

public sealed class ItemLostInboxHandler(ICommandHandler<ItemSetLostCommand> handler) : IInboxMessageHandler<InboxItemLostPayload>
{
    public Task HandleAsync(Guid messageId, InboxItemLostPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        return handler.HandleAsync(new ItemSetLostCommand(payload.ItemGuid, true), cancellationToken);
    }
}

public sealed class ItemFoundInboxHandler(ICommandHandler<ItemSetLostCommand> handler) : IInboxMessageHandler<InboxItemFoundPayload>
{
    public Task HandleAsync(Guid messageId, InboxItemFoundPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        return handler.HandleAsync(
            new ItemSetLostCommand(payload.ItemGuid, false),
            cancellationToken);
    }
}
