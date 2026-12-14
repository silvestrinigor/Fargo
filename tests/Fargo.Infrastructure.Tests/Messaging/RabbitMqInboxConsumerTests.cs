using Fargo.Application.Common.Exceptions;
using Fargo.Application.Inbox;
using Fargo.Core.Entities.Actors;
using Fargo.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Testcontainers.RabbitMq;

namespace Fargo.Infrastructure.Tests.Messaging;

public class RabbitMqInboxConsumerHeaderTests
{
    [Fact]
    public void ReadHeaders_ShouldDecodeTheBytesTheClientDelivers()
    {
        var properties = new BasicProperties
        {
            Headers = new Dictionary<string, object?>
            {
                [InboxMessageHeaders.SourceIpHeader] = Encoding.UTF8.GetBytes("203.0.113.9"),
                [InboxMessageHeaders.CorrelationIdHeader] = "corr-1",
            },
        };

        var headers = RabbitMqInboxConsumer.ReadHeaders(properties);

        Assert.Equal("203.0.113.9", headers.SourceIp);
        Assert.Equal("corr-1", headers.CorrelationId);
        Assert.Null(headers.UserAgent);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(3, 3)]
    [InlineData(0, 1)]
    [InlineData("x", 1)]
    public void ReadAttempt_ShouldDefaultToTheFirstAttempt(object? header, int expected)
    {
        var properties = new BasicProperties
        {
            Headers = header is null ? null : new Dictionary<string, object?> { [RabbitMqInboxConsumer.AttemptHeader] = header },
        };

        Assert.Equal(expected, RabbitMqInboxConsumer.ReadAttempt(properties));
    }
}

/// <summary>
/// The inbox consumer against a real RabbitMQ broker in a throwaway container (Docker required), with an in-memory
/// store and test handlers, so only the acknowledge, retry and dead-letter behavior is under test.
/// </summary>
public sealed class RabbitMqInboxConsumerTests : IAsyncLifetime
{
    private static readonly Guid ActorGuid = Guid.NewGuid();

    private readonly RabbitMqContainer container = new RabbitMqBuilder("rabbitmq:4-management").Build();

    private IConnection connection = null!;

    public async Task InitializeAsync()
    {
        await container.StartAsync();

        connection = await new ConnectionFactory { Uri = new Uri(container.GetConnectionString()) }.CreateConnectionAsync();
    }

    public async Task DisposeAsync()
    {
        await connection.DisposeAsync();

        await container.DisposeAsync();
    }

    private sealed record TestPayload(string Mode, int FailTimes = 0);

    private sealed class TestHandler : IInboxMessageHandler<TestPayload>
    {
        public ConcurrentDictionary<Guid, int> Calls { get; } = new();

        public Task HandleAsync(Guid messageId, TestPayload payload, CancellationToken cancellationToken = default)
        {
            var call = Calls.AddOrUpdate(messageId, 1, (_, n) => n + 1);

            return payload.Mode switch
            {
                "reject" => throw new FargoApplicationException("not allowed"),
                "flaky" when call <= payload.FailTimes => throw new InvalidOperationException("database down"),
                _ => Task.CompletedTask,
            };
        }
    }

    private sealed class MemoryRepository : IInboxMessageRepository
    {
        public ConcurrentDictionary<Guid, InboxMessageStatus> Rows { get; } = new();

        public Task<bool> TryReceiveAsync(Guid messageId, Guid actorGuid, string messageType, string? correlationId, DateTimeOffset now, CancellationToken cancellationToken = default)
            => Task.FromResult(Rows.TryAdd(messageId, InboxMessageStatus.Received));

        public Task<InboxMessageStatus?> GetStatusAsync(Guid messageId, CancellationToken cancellationToken = default)
            => Task.FromResult<InboxMessageStatus?>(Rows.TryGetValue(messageId, out var status) ? status : null);

        public Task<ActorType?> GetActorTypeAsync(Guid actorGuid, CancellationToken cancellationToken = default)
            => Task.FromResult<ActorType?>(ActorType.User);

        public Task MarkProcessedAsync(Guid messageId, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            Rows[messageId] = InboxMessageStatus.Processed;

            return Task.CompletedTask;
        }

        public Task MarkFailedAsync(Guid messageId, string error, DateTimeOffset now, CancellationToken cancellationToken = default)
        {
            Rows[messageId] = InboxMessageStatus.Failed;

            return Task.CompletedTask;
        }

        public Task<int> PurgeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private (RabbitMqInboxConsumer Consumer, InboxOptions Options, TestHandler Handler, MemoryRepository Repository) Build(string name, int maxAttempts = 3)
    {
        var handler = new TestHandler();
        var repository = new MemoryRepository();

        var services = new ServiceCollection();
        services.AddScoped<InboxExecutionContext>();

        services.AddSingleton<IInboxMessageRepository>(repository);

        services.AddSingleton(TimeProvider.System);

        services.AddScoped<InboxMessageRegistry>();

        services.AddScoped<InboxMessageProcessor>();

        services.AddInboxMessage<TestPayload>("Test", _ => handler);

        var provider = services.BuildServiceProvider();

        var options = new InboxOptions
        {
            Queue = $"fargo.inbox.{name}",
            Exchange = $"fargo.inbox.{name}",
            MaxAttempts = maxAttempts,
            RetryDelay = TimeSpan.FromMilliseconds(50),
            MaxRetryDelay = TimeSpan.FromMilliseconds(100),
        };

        var consumer = new RabbitMqInboxConsumer(
            () => connection,
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(options),
            Options.Create(new RabbitMqConsumerOptions()),
            TimeProvider.System,
            NullLogger<RabbitMqInboxConsumer>.Instance);

        return (consumer, options, handler, repository);
    }

    private static byte[] Body(Guid messageId, string mode, int failTimes = 0)
        => JsonSerializer.SerializeToUtf8Bytes(
            new InboxEnvelope(
                ActorGuid,
                messageId,
                "Test",
                DateTimeOffset.UtcNow,
                JsonSerializer.SerializeToElement(new TestPayload(mode, failTimes), InboxEnvelope.JsonOptions)),
            InboxEnvelope.JsonOptions);

    // One long-lived channel each for publishing and for counting, so the test never closes a channel while the
    // broker is still answering on it.
    private IChannel? publishChannel;
    private IChannel? countChannel;

    private async Task PublishAsync(InboxOptions options, byte[] body)
    {
        publishChannel ??= await connection.CreateChannelAsync();

        await publishChannel.BasicPublishAsync(options.Exchange, string.Empty, mandatory: false, new BasicProperties { DeliveryMode = DeliveryModes.Persistent }, body);
    }

    private async Task<int> DeadLettersAsync(InboxOptions options)
    {
        countChannel ??= await connection.CreateChannelAsync();

        return (int)await countChannel.MessageCountAsync(options.DeadLetterQueue);
    }

    // The test declares the topology first, so a publish never races the consumer's own declaration.
    private async Task StartAsync(RabbitMqInboxConsumer consumer, InboxOptions options)
    {
        publishChannel ??= await connection.CreateChannelAsync();

        await RabbitMqInboxConsumer.DeclareTopologyAsync(publishChannel, options, CancellationToken.None);

        await consumer.StartAsync(CancellationToken.None);
    }

    private static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }

    [Fact]
    public async Task AValidMessage_ShouldBeAppliedOnceAndAcknowledged()
    {
        var (consumer, options, handler, repository) = Build(nameof(AValidMessage_ShouldBeAppliedOnceAndAcknowledged));
        using var _ = consumer;
        await StartAsync(consumer, options);

        var id = Guid.NewGuid();
        var body = Body(id, "ok");

        // The consumer declares the topology in the background; publish after it exists, twice to prove deduplication.
        await PublishAsync(options, body);

        await PublishAsync(options, body);

        Assert.True(await WaitUntilAsync(() => Task.FromResult(repository.Rows.TryGetValue(id, out var s) && s == InboxMessageStatus.Processed)));
        await Task.Delay(500);
        Assert.Equal(1, handler.Calls[id]);
        Assert.Equal(0, await DeadLettersAsync(options));

        await consumer.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ARejectedMessageAndAnInvalidBody_ShouldGoToTheDeadLetterQueueWithoutRetry()
    {
        var (consumer, options, handler, repository) = Build(nameof(ARejectedMessageAndAnInvalidBody_ShouldGoToTheDeadLetterQueueWithoutRetry));
        using var _ = consumer;
        await StartAsync(consumer, options);

        var id = Guid.NewGuid();

        await PublishAsync(options, Body(id, "reject"));

        await PublishAsync(options, Encoding.UTF8.GetBytes("not json"));

        Assert.True(await WaitUntilAsync(async () => await DeadLettersAsync(options) == 2));
        Assert.Equal(1, handler.Calls[id]);
        Assert.Equal(InboxMessageStatus.Failed, repository.Rows[id]);

        await consumer.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ATransientFailure_ShouldBeRetriedUntilItSucceeds()
    {
        var (consumer, options, handler, repository) = Build(nameof(ATransientFailure_ShouldBeRetriedUntilItSucceeds));
        using var _ = consumer;
        await StartAsync(consumer, options);

        var id = Guid.NewGuid();

        await PublishAsync(options, Body(id, "flaky", failTimes: 2));

        Assert.True(await WaitUntilAsync(() => Task.FromResult(repository.Rows.TryGetValue(id, out var s) && s == InboxMessageStatus.Processed)));
        Assert.Equal(3, handler.Calls[id]);
        Assert.Equal(0, await DeadLettersAsync(options));

        await consumer.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ATransientFailureThatNeverEnds_ShouldGoToTheDeadLetterQueueAfterTheMaximumAttempts()
    {
        var (consumer, options, handler, repository) = Build(nameof(ATransientFailureThatNeverEnds_ShouldGoToTheDeadLetterQueueAfterTheMaximumAttempts), maxAttempts: 3);
        using var _ = consumer;
        await StartAsync(consumer, options);

        var id = Guid.NewGuid();

        await PublishAsync(options, Body(id, "flaky", failTimes: 100));

        Assert.True(await WaitUntilAsync(async () => await DeadLettersAsync(options) == 1));
        Assert.Equal(3, handler.Calls[id]);
        Assert.Equal(InboxMessageStatus.Failed, repository.Rows[id]);

        await consumer.StopAsync(CancellationToken.None);
    }
}
