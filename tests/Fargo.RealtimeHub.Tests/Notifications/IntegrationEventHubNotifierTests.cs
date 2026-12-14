using Fargo.Application.IntegrationEvents;
using Fargo.Core.Entities.Actors;
using Fargo.RealtimeHub.Connections;
using Fargo.RealtimeHub.Contracts;
using Fargo.RealtimeHub.Hubs;
using Fargo.RealtimeHub.Notifications;
using Fargo.RealtimeHub.Tests.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using System.Text.Json.Nodes;

namespace Fargo.RealtimeHub.Tests.Notifications;

public class IntegrationEventHubNotifierTests
{
    private static readonly Guid PartitionA = Guid.NewGuid();
    private static readonly Guid PartitionB = Guid.NewGuid();

    private readonly RealtimeConnectionRegistry registry = new();
    private readonly IHubContext<FargoHub, IFargoRealtimeClient> hubContext =
        Substitute.For<IHubContext<FargoHub, IFargoRealtimeClient>>();
    private readonly IFargoRealtimeClient targetedClients = Substitute.For<IFargoRealtimeClient>();

    private readonly List<(IReadOnlyList<string> Ids, EntityChangedNotification Notification)> deliveries = [];

    private IReadOnlyList<string>? targetedIds;

    public IntegrationEventHubNotifierTests()
    {
        hubContext.Clients
            .Clients(Arg.Do<IReadOnlyList<string>>(ids => targetedIds = ids))
            .Returns(targetedClients);
        targetedClients
            .When(client => client.EntityChanged(Arg.Any<EntityChangedNotification>()))
            .Do(call => deliveries.Add((targetedIds!, call.Arg<EntityChangedNotification>())));
    }

    private IntegrationEventHubNotifier CreateNotifier()
        => new(hubContext, registry, NullLogger<IntegrationEventHubNotifier>.Instance);

    private static IntegrationEventMessage NewEvent(string eventType, params Guid[] partitions)
        => NewEvent(eventType, IntegrationEventTypes.EntityOf(eventType), partitions);

    private static IntegrationEventMessage NewEvent(string eventType, string entityType, params Guid[] partitions)
        => new(Guid.CreateVersion7(), eventType, DateTimeOffset.UtcNow, Guid.NewGuid(), entityType, Guid.NewGuid(), partitions);

    private static IntegrationEventMessage NewEvent(string eventType, JsonObject data, params Guid[] partitions)
        => NewEvent(eventType, partitions) with { Data = data };

    private static JsonObject? DataOf(IReadOnlyList<(IReadOnlyList<string> Ids, EntityChangedNotification Notification)> sent, string id)
        => sent.Single(delivery => delivery.Ids.Contains(id)).Notification.Data;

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
            n.EventType == message.EventType &&
            n.ActorGuid == message.ActorGuid &&
            n.EventId == message.EventId &&
            n.OccurredAt == message.OccurredAt));
    }

    [Fact]
    public async Task HandleAsync_ShouldGiveEachConnectionOnlyTheDataItsPermissionsAllow()
    {
        registry.Add(RealtimeConnectionRegistryTests.NewConnectionWithPermissions("both", [PartitionA], ActionType.ReadArticle, ActionType.ReadArticleEvents));

        registry.Add(RealtimeConnectionRegistryTests.NewConnectionWithPermissions("name", [PartitionA], ActionType.ReadArticle));

        registry.Add(RealtimeConnectionRegistryTests.NewConnectionWithPermissions("details", [PartitionA], ActionType.ReadArticleEvents));

        registry.Add(RealtimeConnectionRegistryTests.NewConnectionWithPermissions("none", [PartitionA], ActionType.ReadItem));
        var message = NewEvent(
            IntegrationEventTypes.ArticleEdited,
            new JsonObject { ["name"] = "Widget", ["changedFields"] = new JsonArray("name") },
            PartitionA);

        await CreateNotifier().HandleAsync(message);

        Assert.Equal(4, deliveries.Count);
        Assert.Equal(["changedFields", "name"], DataOf(deliveries, "both")!.Select(p => p.Key).Order());
        Assert.Equal(["name"], DataOf(deliveries, "name")!.Select(p => p.Key));
        Assert.Equal("Widget", (string?)DataOf(deliveries, "name")!["name"]);
        Assert.Equal(["changedFields"], DataOf(deliveries, "details")!.Select(p => p.Key));
        Assert.Null(DataOf(deliveries, "none"));
    }

    [Fact]
    public async Task HandleAsync_ShouldTellTheConnectionsOfOneGroupTogether()
    {
        registry.Add(RealtimeConnectionRegistryTests.NewConnectionWithPermissions("a", [PartitionA], ActionType.ReadArticle));

        registry.Add(RealtimeConnectionRegistryTests.NewConnectionWithPermissions("b", [PartitionA], ActionType.ReadArticle));

        await CreateNotifier().HandleAsync(NewEvent(IntegrationEventTypes.ArticleEdited, new JsonObject { ["name"] = "Widget" }, PartitionA));

        Assert.Equal(["a", "b"], Assert.Single(deliveries).Ids.Order());
    }

    [Theory]
    [InlineData("article-item.added", "article-item", ActionType.ReadArticle, ActionType.ReadArticleItemEvents)]
    [InlineData("item.moved", "item", ActionType.ReadArticle, ActionType.ReadItemEvents)]
    [InlineData("container.capacity-changed", "container", ActionType.ReadArticle, ActionType.ReadItemEvents)]
    [InlineData("user.edited", "user", ActionType.ReadUser, ActionType.ReadUserEvents)]
    [InlineData("user-group.edited", "user-group", ActionType.ReadUserGroup, ActionType.ReadUserGroupEvents)]
    [InlineData("service-account.edited", "service-account", ActionType.ReadServiceAccount, ActionType.ReadServiceAccountEvents)]
    [InlineData("partition.edited", "partition", ActionType.ReadPartition, ActionType.ReadPartitionEvents)]
    public async Task HandleAsync_ShouldRequireTheReadPermissionsOfTheEntityOfTheEvent(
        string eventType,
        string entityType,
        ActionType readEntity,
        ActionType readEvents)
    {
        registry.Add(RealtimeConnectionRegistryTests.NewConnectionWithPermissions("name", [PartitionA], readEntity));

        registry.Add(RealtimeConnectionRegistryTests.NewConnectionWithPermissions("details", [PartitionA], readEvents));
        var message = NewEvent(eventType, entityType, PartitionA) with
        {
            Data = new JsonObject { ["name"] = "X", ["quantity"] = 2 },
        };

        await CreateNotifier().HandleAsync(message);

        Assert.Equal(["name"], DataOf(deliveries, "name")!.Select(p => p.Key));
        Assert.Equal(["quantity"], DataOf(deliveries, "details")!.Select(p => p.Key));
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
    [InlineData("container.capacity-changed", "container", "item", "edited")]
    [InlineData("article-item.added", "article-item", "article", "stock-changed")]
    [InlineData("article-item.removed", "article-item", "article", "stock-changed")]
    [InlineData("article-item.consumed", "article-item", "article", "stock-changed")]
    [InlineData("article-item.produced", "article-item", "article", "stock-changed")]
    [InlineData("item.stock-added", "item", "item", "stock-changed")]
    [InlineData("item.stock-moved-to", "item", "item", "stock-changed")]
    [InlineData("item.stock-moved-from", "item", "item", "stock-changed")]
    [InlineData("item.stock-consumed", "item", "item", "stock-changed")]
    [InlineData("item.consumed", "item", "item", "edited")]
    [InlineData("item.restored", "item", "item", "edited")]
    public void ToNotification_ShouldMapTheEntityAndTheChange(string eventType, string entityType, string expectedEntity, string expectedChange)
    {
        var notification = IntegrationEventNotifications.ToNotification(NewEvent(eventType, entityType, PartitionA));

        Assert.NotNull(notification);
        Assert.Equal(expectedEntity, notification.EntityType);
        Assert.Equal(expectedChange, notification.ChangeType);
        Assert.Equal(eventType, notification.EventType);
    }
}
