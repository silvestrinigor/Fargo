using Fargo.Application.Abstractions;
using Fargo.Application.Commands.Items;
using Fargo.Application.Dtos.Items;
using Fargo.Core.Events;
using UnitsNet;
using UnitsNet.Units;

namespace Fargo.Application.Inbox;

/// <summary>
/// Applies an <c>ArticleItemEvent*</c> message as an <see cref="ArticleItemEventCreateCommand"/>, with the message id as the
/// idempotency key.
/// </summary>
public sealed class StockEventInboxHandler(
    ICommandHandler<ArticleItemEventCreateCommand, Guid> handler,
    ArticleItemEventType eventType) : IInboxMessageHandler<InboxStockEventPayload>
{
    public async Task HandleAsync(Guid messageId, InboxStockEventPayload payload, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        var create = new ArticleItemEventCreateDto(
            payload.ArticleGuid,
            eventType,
            Scalar.From(payload.Quantity, ScalarUnit.Amount),
            payload.FromItemContainerGuid,
            payload.ToItemContainerGuid,
            payload.ItemContainerGuid,
            payload.OccurredAt,
            payload.EnforceMaxMass,
            payload.EnforceMaxVolume);

        await handler.HandleAsync(new ArticleItemEventCreateCommand(create, messageId), cancellationToken);
    }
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
            new ItemSetLostCommand(
                payload.ItemGuid, false, payload.ParentItemContainerGuid, payload.EnforceMaxMass, payload.EnforceMaxVolume),
            cancellationToken);
    }
}
