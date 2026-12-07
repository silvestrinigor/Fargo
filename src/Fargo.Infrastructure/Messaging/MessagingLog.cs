using Microsoft.Extensions.Logging;

namespace Fargo.Infrastructure.Messaging;

internal static partial class MessagingLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Consuming {BindingKey} events from exchange {Exchange} through queue {Queue}.")]
    internal static partial void ConsumerSubscribed(this ILogger logger, string exchange, string bindingKey, string queue);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RabbitMQ consumer stopped: {Reason}. Resubscribing in {Delay}.")]
    internal static partial void ConsumerChannelClosed(this ILogger logger, string reason, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Error, Message = "RabbitMQ consumer failed to subscribe; retrying in {Delay}.")]
    internal static partial void ConsumerSubscribeFailed(this ILogger logger, Exception exception, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Dropped message {MessageId} with routing key {RoutingKey}: {Reason}.")]
    internal static partial void ConsumerMessageDropped(this ILogger logger, string? messageId, string routingKey, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Handling event {EventId} ({EventType}) failed; the event is skipped.")]
    internal static partial void ConsumerHandlerFailed(this ILogger logger, Exception exception, Guid eventId, string eventType);

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying commands from inbox queue {Queue} (exchange {Exchange}).")]
    internal static partial void InboxSubscribed(this ILogger logger, string queue, string exchange);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Inbox consumer stopped: {Reason}. Resubscribing in {Delay}.")]
    internal static partial void InboxChannelClosed(this ILogger logger, string reason, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Error, Message = "Inbox consumer failed to subscribe; retrying in {Delay}.")]
    internal static partial void InboxSubscribeFailed(this ILogger logger, Exception exception, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rejected inbox message {MessageId}: the body is not a valid envelope. It goes to the dead-letter queue.")]
    internal static partial void InboxMessageInvalid(this ILogger logger, string? messageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rejected inbox message {MessageId} ({MessageType}) from actor {ActorGuid}: {Error}")]
    internal static partial void InboxMessageRejected(this ILogger logger, Guid messageId, string messageType, Guid actorGuid, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Inbox message {MessageId} ({MessageType}): {Outcome}.")]
    internal static partial void InboxMessageApplied(this ILogger logger, Guid messageId, string messageType, Fargo.Application.Inbox.InboxOutcome outcome);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Inbox message {MessageId} ({MessageType}) failed on attempt {Attempt}; trying again in {Delay}.")]
    internal static partial void InboxMessageRetrying(this ILogger logger, Exception exception, Guid messageId, string messageType, int attempt, TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Error, Message = "Inbox message {MessageId} ({MessageType}) failed {Attempts} times; it goes to the dead-letter queue.")]
    internal static partial void InboxMessageExhausted(this ILogger logger, Exception exception, Guid messageId, string messageType, int attempts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not record inbox message {MessageId} as failed.")]
    internal static partial void InboxRecordFailedFailed(this ILogger logger, Exception exception, Guid messageId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Inbox delivery {MessageId} could not be completed; the broker will deliver it again.")]
    internal static partial void InboxDeliveryFailed(this ILogger logger, Exception exception, string? messageId);
}
