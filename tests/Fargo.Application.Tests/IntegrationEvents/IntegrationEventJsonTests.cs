using Fargo.Application.IntegrationEvents;
using Fargo.Core.Events;
using System.Text;
using System.Text.Json.Nodes;

namespace Fargo.Application.Tests.IntegrationEvents;

public class IntegrationEventJsonTests
{
    private static readonly Guid EventId = Guid.Parse("6f1c2b3a-0000-7000-8000-000000000001");
    private static readonly Guid ArticleGuid = Guid.Parse("a3e9d1c2-0000-4000-8000-000000000002");
    private static readonly Guid ActorGuid = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");
    private static readonly Guid PartitionA = Guid.Parse("10000000-0000-4000-8000-000000000001");
    private static readonly Guid PartitionB = Guid.Parse("20000000-0000-4000-8000-000000000002");
    private static readonly DateTimeOffset OccurredAt = new(2026, 11, 6, 14, 3, 22, TimeSpan.Zero);

    // The wire format consumers depend on. Changing it is a schema version bump.
    private const string EditedJson =
        """{"eventId":"6f1c2b3a-0000-7000-8000-000000000001","eventType":"article.edited","occurredAt":"2026-11-06T14:03:22+00:00","actorGuid":"7a1c0000-0000-4000-8000-0000000000ac","entityType":"article","entityGuid":"a3e9d1c2-0000-4000-8000-000000000002","partitionGuids":["10000000-0000-4000-8000-000000000001","20000000-0000-4000-8000-000000000002"],"data":{"changedFields":["name"]}}""";

    private static IntegrationEventMessage Edited() => new(
        EventId,
        IntegrationEventTypes.ArticleEdited,
        OccurredAt,
        ActorGuid,
        IntegrationEntityTypes.Article,
        ArticleGuid,
        [PartitionA, PartitionB],
        new JsonObject { ["changedFields"] = new JsonArray("name") });

    [Fact]
    public void Serialize_ShouldWriteTheEnvelope()
        => Assert.Equal(EditedJson, IntegrationEventJson.Serialize(Edited()));

    [Fact]
    public void Deserialize_ShouldRoundTripTheSerializedMessage()
    {
        var message = IntegrationEventJson.Deserialize(Encoding.UTF8.GetBytes(EditedJson));

        Assert.NotNull(message);
        Assert.Equal(EventId, message.EventId);
        Assert.Equal(IntegrationEventTypes.ArticleEdited, message.EventType);
        Assert.Equal(OccurredAt, message.OccurredAt);
        Assert.Equal(ActorGuid, message.ActorGuid);
        Assert.Equal(IntegrationEntityTypes.Article, message.EntityType);
        Assert.Equal(ArticleGuid, message.EntityGuid);
        Assert.Equal([PartitionA, PartitionB], message.PartitionGuids);
        Assert.Equal("name", message.Data!["changedFields"]![0]!.GetValue<string>());
    }

    [Fact]
    public void Deserialize_AVersionTwoArticleBody_ShouldReturnNull()
    {
        // Version 2 named the article in articleGuid and had no actor or entity type.
        const string versionTwo =
            """{"eventId":"6f1c2b3a-0000-7000-8000-000000000001","eventType":"article.edited","occurredAt":"2026-11-06T14:03:22+00:00","articleGuid":"a3e9d1c2-0000-4000-8000-000000000002","partitionGuids":[]}""";

        Assert.Null(IntegrationEventJson.Deserialize(Encoding.UTF8.GetBytes(versionTwo)));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{"eventId":"6f1c2b3a-0000-7000-8000-000000000001","eventType":"article.edited","actorGuid":"7a1c0000-0000-4000-8000-0000000000ac","entityType":"article","entityGuid":"a3e9d1c2-0000-4000-8000-000000000002"}""")]
    public void Deserialize_WhenTheBodyIsNotACompleteEvent_ShouldReturnNull(string body)
        => Assert.Null(IntegrationEventJson.Deserialize(Encoding.UTF8.GetBytes(body)));

    [Fact]
    public void SchemaVersion_ShouldBeThree()
        => Assert.Equal(3, IntegrationEventMessage.SchemaVersion);

    [Fact]
    public void EventTypes_ShouldBeEntityThenKebabCaseChange()
    {
        Assert.Equal("article.partitions-changed", IntegrationEventTypes.For(IntegrationEntityTypes.Article, ArticleEventType.PartitionsChanged));
        Assert.Equal("user-group.parent-changed", IntegrationEventTypes.For(IntegrationEntityTypes.UserGroup, UserGroupEventType.ParentChanged));
        Assert.Equal("user.password-expiration-changed", IntegrationEventTypes.For(IntegrationEntityTypes.User, UserEventType.PasswordExpirationChanged));
        Assert.Equal("service-account.deleted", IntegrationEventTypes.Deleted(IntegrationEntityTypes.ServiceAccount));
        Assert.Equal("user-group", IntegrationEventTypes.EntityOf("user-group.created"));
    }

    [Theory]
    [InlineData(IntegrationEventTypes.ArticleCreated, "article.created")]
    [InlineData(IntegrationEventTypes.ArticleEdited, "article.edited")]
    [InlineData(IntegrationEventTypes.ArticleDeleted, "article.deleted")]
    [InlineData(IntegrationEventTypes.ItemCreated, "item.created")]
    [InlineData(IntegrationEventTypes.ItemMoved, "item.moved")]
    [InlineData(IntegrationEventTypes.ItemDeleted, "item.deleted")]
    public void EventTypes_ShouldBeStableRoutingKeys(string actual, string expected)
        => Assert.Equal(expected, actual);

    [Fact]
    public void OutboxMessage_ShouldStoreTheActorAndTheEntity()
    {
        var message = OutboxMessage.FromEvent(Edited());

        Assert.Equal(EventId, message.EventId);
        Assert.Equal(ArticleGuid, message.AggregateGuid);
        Assert.Equal(ActorGuid, message.ActorGuid);
        Assert.Equal(3, message.SchemaVersion);
        Assert.Equal(EditedJson, message.Body);
        Assert.Equal(ActorGuid, message.ToOutboundEvent().ActorGuid);
    }
}