using Fargo.Application.IntegrationEvents;
using Fargo.Realtime.Connections;
using Fargo.Realtime.Contracts;
using Fargo.Realtime.Hubs;
using Fargo.Realtime.Notifications;
using Fargo.Realtime.Tests.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Fargo.Realtime.Tests.Notifications;

public class IntegrationEventHubNotifierTests
{
    private static readonly Guid PartitionA = Guid.NewGuid();
    private static readonly Guid PartitionB = Guid.NewGuid();

    private readonly RealtimeConnectionRegistry registry = new();
    private readonly IHubContext<FargoHub, IFargoRealtimeClient> hubContext =
        Substitute.For<IHubContext<FargoHub, IFargoRealtimeClient>>();
    private readonly IFargoRealtimeClient targetedClients = Substitute.For<IFargoRealtimeClient>();

    private IReadOnlyList<string>? targetedIds;

    public IntegrationEventHubNotifierTests()
    {
        hubContext.Clients
            .Clients(Arg.Do<IReadOnlyList<string>>(ids => targetedIds = ids))
            .Returns(targetedClients);
    }

    private IntegrationEventHubNotifier CreateNotifier()
        => new(hubContext, registry, NullLogger<IntegrationEventHubNotifier>.Instance);

    private static IntegrationEventMessage NewEvent(string eventType, params Guid[] partitions)
        => NewEvent(eventType, IntegrationEventTypes.EntityOf(eventType), partitions);

    private static IntegrationEventMessage NewEvent(string eventType, string entityType, params Guid[] partitions)
        => new(Guid.CreateVersion7(), eventType, DateTimeOffset.UtcNow, Guid.NewGuid(), entityType, Guid.NewGuid(), partitions);

    [Fact]
    public async Task HandleAsync_ShouldNotifyOnlyConnectionsWithAccessToAPartition()
    {
        registry.Add(RealtimeConnectionRegistryTests.NewConnection("a", PartitionA));
        registry.Add(RealtimeConnectionRegistryTests.NewConnection("b", PartitionB));
        var message = NewEvent(IntegrationEventTypes.ArticleEdited, PartitionA);

        await CreateNotifier().HandleAsync(message);

        Assert.Equal(["a"], targetedIds);
        await targetedClients.Received(1).EntityChanged(Arg.Is<EntityChangedNotification>(n =>
            n != null &&
            n.EntityType == EntityChangedNotification.EntityTypes.Article &&
            n.Guid == message.EntityGuid &&
            n.ChangeType == EntityChangedNotification.ChangeTypes.Edited &&
            n.EventId == message.EventId &&
            n.OccurredAt == message.OccurredAt));
    }

    [Fact]
    public async Task HandleAsync_WhenNoConnectionHasAccess_ShouldSendNothing()
    {
        registry.Add(RealtimeConnectionRegistryTests.NewConnection("b", PartitionB));

        await CreateNotifier().HandleAsync(NewEvent(IntegrationEventTypes.ArticleCreated, PartitionA));

        Assert.Null(targetedIds);
        await targetedClients.DidNotReceiveWithAnyArgs().EntityChanged(default!);
    }

    [Fact]
    public async Task HandleAsync_WhenTheEventHasNoPartitions_ShouldSendNothing()
    {
        registry.Add(RealtimeConnectionRegistryTests.NewConnection("a", PartitionA));

        await CreateNotifier().HandleAsync(NewEvent(IntegrationEventTypes.ArticleCreated));

        await targetedClients.DidNotReceiveWithAnyArgs().EntityChanged(default!);
    }

    [Fact]
    public async Task HandleAsync_WhenTheEntityTypeIsUnknown_ShouldSendNothing()
    {
        registry.Add(RealtimeConnectionRegistryTests.NewConnection("a", PartitionA));

        await CreateNotifier().HandleAsync(NewEvent("supply-order.placed", PartitionA));

        await targetedClients.DidNotReceiveWithAnyArgs().EntityChanged(default!);
    }

    [Theory]
    [InlineData("article.created", "article", "article", "created")]
    [InlineData("article.edited", "article", "article", "edited")]
    [InlineData("article.partitions-changed", "article", "article", "edited")]
    [InlineData("article.deleted", "article", "article", "deleted")]
    [InlineData("user.password-reset", "user", "user", "edited")]
    [InlineData("user-group.created", "user-group", "user-group", "created")]
    [InlineData("service-account.deleted", "service-account", "service-account", "deleted")]
    [InlineData("partition.parent-changed", "partition", "partition", "edited")]
    [InlineData("item.created", "item", "item", "created")]
    [InlineData("item.moved", "item", "item", "edited")]
    [InlineData("item.deleted", "item", "item", "deleted")]
    [InlineData("article-item.added", "article-item", "article", "stock-changed")]
    [InlineData("article-item.removed", "article-item", "article", "stock-changed")]
    public void ToNotification_ShouldMapTheEntityAndTheChange(string eventType, string entityType, string expectedEntity, string expectedChange)
    {
        var notification = IntegrationEventNotifications.ToNotification(NewEvent(eventType, entityType, PartitionA));

        Assert.NotNull(notification);
        Assert.Equal(expectedEntity, notification.EntityType);
        Assert.Equal(expectedChange, notification.ChangeType);
    }
}
