namespace Fargo.Application.Inbox;

/// <summary>
/// Applies the payload of one message type by running the same command the HTTP API runs, so permissions, partitions,
/// domain rules, audit and transactions are the ones the API enforces.
/// </summary>
public interface IInboxMessageHandler<in TPayload>
{
    /// <param name="messageId">The producer's message id. Commands that support an idempotency key take it as the key.</param>
    Task HandleAsync(Guid messageId, TPayload payload, CancellationToken cancellationToken = default);
}
