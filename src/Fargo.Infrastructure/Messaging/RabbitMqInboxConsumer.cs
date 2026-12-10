using Fargo.Application.Inbox;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;

namespace Fargo.Infrastructure.Messaging;

/// <summary>
/// Takes commands from the inbox queue and applies each one, in its own DI scope, through
/// <see cref="InboxMessageProcessor"/>.
/// </summary>
/// <remarks>
/// <para>
/// Messages are applied one at a time and acknowledged after the result is recorded. A message that was applied, or
/// that was already applied, is acknowledged. A message that can never succeed (not a valid envelope, or rejected by
/// the processor) is rejected without requeue, so the queue's dead-letter exchange parks it in the dead-letter queue.
/// A transient failure waits an increasing delay and is published again to the queue with an incremented
/// <see cref="AttemptHeader"/>; after <see cref="InboxOptions.MaxAttempts"/> attempts it is recorded as failed and
/// dead-lettered.
/// </para>
/// <para>
/// The queue and the exchanges are declared by the consumer, durable. When the broker is unreachable or the channel
/// closes, the consumer subscribes again after a delay that doubles up to
/// <see cref="RabbitMqConsumerOptions.MaxRetryDelay"/>.
/// </para>
/// </remarks>
public sealed class RabbitMqInboxConsumer(
    Func<IConnection> connectionFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<InboxOptions> inboxOptions,
    IOptions<RabbitMqConsumerOptions> consumerOptions,
    TimeProvider timeProvider,
    ILogger<RabbitMqInboxConsumer> logger
) : BackgroundService
{
    public const string AttemptHeader = "x-attempt";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        var settings = consumerOptions.Value;
        var consecutiveFailures = 0;

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan delay;

            try
            {
                var reason = await ConsumeUntilClosedAsync(() => consecutiveFailures = 0, stoppingToken);

                consecutiveFailures++;
                delay = RabbitMqIntegrationEventConsumer.GetRetryDelay(settings, consecutiveFailures);

                logger.InboxChannelClosed(reason, delay);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                consecutiveFailures++;
                delay = RabbitMqIntegrationEventConsumer.GetRetryDelay(settings, consecutiveFailures);

                logger.InboxSubscribeFailed(exception, delay);
            }

            try
            {
                await Task.Delay(delay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>
    /// Declares the exchange, the queue and the dead-letter queue. Public so a test or an operator tool can create them
    /// without consuming.
    /// </summary>
    public static async Task DeclareTopologyAsync(IChannel channel, InboxOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);

        ArgumentNullException.ThrowIfNull(options);

        await channel.ExchangeDeclareAsync(
            options.DeadLetterExchange, ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            options.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);

        await channel.QueueBindAsync(options.DeadLetterQueue, options.DeadLetterExchange, string.Empty, cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            options.Exchange, ExchangeType.Fanout, durable: true, autoDelete: false, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            options.Queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = options.DeadLetterExchange },
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(options.Queue, options.Exchange, string.Empty, cancellationToken: cancellationToken);
    }

    private async Task<string> ConsumeUntilClosedAsync(Action onSubscribed, CancellationToken stoppingToken)
    {
        var options = inboxOptions.Value;

        var connection = connectionFactory();

        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        var closed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        channel.ChannelShutdownAsync += (_, args) =>
        {
            closed.TrySetResult(args.ReplyText);

            return Task.CompletedTask;
        };

        await DeclareTopologyAsync(channel, options, stoppingToken);

        await channel.BasicQosAsync(0, options.PrefetchCount, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(channel, delivery, stoppingToken);

        await channel.BasicConsumeAsync(options.Queue, autoAck: false, consumer, stoppingToken);

        onSubscribed();

        logger.InboxSubscribed(options.Queue, options.Exchange);

        return await closed.Task.WaitAsync(stoppingToken);
    }

    private async Task OnReceivedAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        try
        {
            await HandleDeliveryAsync(channel, delivery, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down: leave the message unacknowledged so the broker delivers it again.
        }
        catch (Exception exception)
        {
            // The channel failed under us (for example it closed while publishing the retry). The message was not
            // acknowledged, so the broker delivers it again after the consumer resubscribes.
            logger.InboxDeliveryFailed(exception, delivery.BasicProperties.MessageId);
        }
    }

    private async Task HandleDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken stoppingToken)
    {
        var envelope = InboxEnvelope.Deserialize(delivery.Body.Span);

        if (envelope is null)
        {
            logger.InboxMessageInvalid(delivery.BasicProperties.MessageId);

            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);

            return;
        }

        var headers = ReadHeaders(delivery.BasicProperties);
        var attempt = ReadAttempt(delivery.BasicProperties);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            var processor = scope.ServiceProvider.GetRequiredService<InboxMessageProcessor>();

            var result = await processor.ProcessAsync(envelope, headers, stoppingToken);

            switch (result.Outcome)
            {
                case InboxOutcome.Rejected:
                    logger.InboxMessageRejected(envelope.MessageId, envelope.MessageType, envelope.ActorGuid, result.Error!);

                    await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);

                    break;

                default:
                    logger.InboxMessageApplied(envelope.MessageId, envelope.MessageType, result.Outcome);

                    await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);

                    break;
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            await HandleTransientFailureAsync(channel, delivery, envelope, attempt, exception, stoppingToken);
        }
    }

    private async Task HandleTransientFailureAsync(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        InboxEnvelope envelope,
        int attempt,
        Exception exception,
        CancellationToken stoppingToken)
    {
        var options = inboxOptions.Value;

        if (attempt >= options.MaxAttempts)
        {
            logger.InboxMessageExhausted(exception, envelope.MessageId, envelope.MessageType, attempt);

            await RecordFailedAsync(envelope.MessageId, $"Gave up after {attempt} attempts: {exception.Message}", stoppingToken);

            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, CancellationToken.None);

            return;
        }

        var delay = RabbitMqIntegrationEventConsumer.GetRetryDelay(
            new RabbitMqConsumerOptions { RetryDelay = options.RetryDelay, MaxRetryDelay = options.MaxRetryDelay }, attempt);

        logger.InboxMessageRetrying(exception, envelope.MessageId, envelope.MessageType, attempt, delay);

        await Task.Delay(delay, timeProvider, stoppingToken);

        var properties = new BasicProperties(delivery.BasicProperties)
        {
            Headers = new Dictionary<string, object?>(delivery.BasicProperties.Headers ?? new Dictionary<string, object?>())
            {
                [AttemptHeader] = attempt + 1,
            },
        };

        // The default exchange routes by queue name. The original is acknowledged only after the copy is published, so
        // a crash between the two delivers it twice, which the message id makes harmless.
        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: options.Queue,
            mandatory: false,
            basicProperties: properties,
            body: delivery.Body,
            cancellationToken: stoppingToken);

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);
    }

    private async Task RecordFailedAsync(Guid messageId, string error, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();

            await scope.ServiceProvider.GetRequiredService<InboxMessageProcessor>()
                .RecordFailedAsync(messageId, error, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The database is probably still down. The message is dead-lettered anyway; its row stays "received".
            logger.InboxRecordFailedFailed(exception, messageId);
        }
    }

    internal static InboxMessageHeaders ReadHeaders(IReadOnlyBasicProperties properties)
        => new(
            ReadString(properties, InboxMessageHeaders.SourceIpHeader),
            ReadString(properties, InboxMessageHeaders.CorrelationIdHeader),
            ReadString(properties, InboxMessageHeaders.UserAgentHeader));

    internal static int ReadAttempt(IReadOnlyBasicProperties properties)
        => properties.Headers?.TryGetValue(AttemptHeader, out var value) == true
            && value is int or long or short or byte
            && Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture) is > 0 and var attempt
                ? attempt
                : 1;

    // The client delivers a string header as bytes.
    private static string? ReadString(IReadOnlyBasicProperties properties, string name)
    {
        if (properties.Headers?.TryGetValue(name, out var value) != true)
        {
            return null;
        }

        return value switch
        {
            string text => text,
            byte[] bytes => Encoding.UTF8.GetString(bytes),
            _ => null,
        };
    }
}
