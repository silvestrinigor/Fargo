using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Requests;
using Fargo.Application.DependencyInjection;
using Fargo.Application.Inbox;
using Fargo.Core.Audits;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.DependencyInjection;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace Fargo.Infrastructure.Tests.Inbox;

/// <summary>
/// The inbox against real PostgreSQL with the real application pipeline: the processor runs the same command handlers
/// as the API, as the actor named in the message.
/// </summary>
public class InboxProcessingIntegrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private Guid actorGuid;
    private Guid articleGuid;
    private Guid boxGuid;
    private Guid otherBoxGuid;
    private Guid actorWithoutPermissionGuid;

    public async Task InitializeAsync()
    {
        await using var context = postgres.CreateContext();

        var global = await context.Partitions.SingleOrDefaultAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid);

        if (global is null)
        {
            global = Partition.CreateGlobalPartition(new Name("global"));
            context.Partitions.Add(global);
        }

        var actor = Actor.NewUser(new Nameid($"inbox-{Guid.NewGuid():N}"[..20]));
        actor.AddPermission(ActionType.CreateItem);

        actor.AddPermission(ActionType.MarkItemLost);

        actor.AddPartitionAccess(global);

        context.Actors.Add(actor);

        var limited = Actor.NewUser(new Nameid($"limited-{Guid.NewGuid():N}"[..20]));
        limited.AddPartitionAccess(global);

        context.Actors.Add(limited);

        var article = Article.NewArticle(new Name($"Stock {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var boxArticle = Article.NewArticleContainer(new Name($"Box {Guid.NewGuid()}"));
        context.Articles.AddRange(article, boxArticle);

        var box = Item.CreateItem(boxArticle);
        var otherBox = Item.CreateItem(boxArticle);
        context.Items.AddRange(box, otherBox);

        await context.SaveChangesAsync();

        actorGuid = actor.Guid;
        articleGuid = article.Guid;
        boxGuid = box.Guid;
        otherBoxGuid = otherBox.Guid;
        actorWithoutPermissionGuid = limited.Guid;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:fargo-database"] = postgres.ConnectionString })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddFargoApplication();

        services.AddFargoInfrastructure(configuration);

        services.AddScoped<ICurrentActor>(sp => sp.GetRequiredService<InboxExecutionContext>());

        services.AddScoped<IRequestContext>(sp => sp.GetRequiredService<InboxExecutionContext>());

        return services.BuildServiceProvider();
    }

    private InboxEnvelope Envelope(string type, object payload, Guid? messageId = null, Guid? actor = null)
        => new(
            actor ?? actorGuid,
            messageId ?? Guid.NewGuid(),
            type,
            DateTimeOffset.UtcNow,
            JsonSerializer.SerializeToElement(payload, InboxEnvelope.JsonOptions));

    private static async Task<InboxResult> ProcessAsync(
        IServiceProvider provider, InboxEnvelope envelope, InboxMessageHeaders? headers = null)
    {
        await using var scope = provider.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<InboxMessageProcessor>()
            .ProcessAsync(envelope, headers ?? new InboxMessageHeaders());
    }

    private async Task<InboxMessage> RowAsync(Guid messageId)
    {
        await using var context = postgres.CreateContext();

        return await context.InboxMessages.AsNoTracking().SingleAsync(m => m.MessageId == messageId);
    }

    private async Task<List<ItemEvent>> StockEventsAsync()
    {
        await using var context = postgres.CreateContext();

        return await context.ItemEvents.AsNoTracking()
            .Where(e => e.ArticleGuid == articleGuid && e.StockEffect != null)
            .ToListAsync();
    }

    [Fact]
    public async Task ACreatedMessage_ShouldRecordTheStockEventAsTheActorAndAuditItAsAnIntegration()
    {
        await using var provider = BuildProvider();
        var envelope = Envelope(
            InboxMessageTypes.ArticleItemEventCreated,
            new InboxStockEventPayload(articleGuid, 5, ItemContainerGuid: boxGuid));

        var result = await ProcessAsync(provider, envelope, new InboxMessageHeaders("203.0.113.9", "corr-1", "producer/1.0"));

        Assert.Equal(InboxOutcome.Processed, result.Outcome);

        var itemEvent = Assert.Single(await StockEventsAsync());
        Assert.Equal(ItemEventType.StockAdded, itemEvent.ItemEventType);
        Assert.Equal(boxGuid, itemEvent.ItemGuid);
        Assert.Equal(actorGuid, itemEvent.ActorGuid);

        var row = await RowAsync(envelope.MessageId);
        Assert.Equal(InboxMessageStatus.Processed, row.Status);
        Assert.NotNull(row.ProcessedAt);
        Assert.Equal("corr-1", row.CorrelationId);

        await using var context = postgres.CreateContext();
        var audit = await context.AuditLogs.AsNoTracking()
            .Where(a => a.ActorGuid == actorGuid && a.AuditLogType == AuditLogType.StockAdd)
            .SingleAsync();
        Assert.Equal(AuditSourceType.Integration, audit.SourceType);
        Assert.Equal("203.0.113.9", audit.IpAddress?.ToString());
    }

    [Fact]
    public async Task AMovedAndADeletedMessage_ShouldRecordTheirEvents()
    {
        await using var provider = BuildProvider();

        await ProcessAsync(provider, Envelope(
            InboxMessageTypes.ArticleItemEventCreated, new InboxStockEventPayload(articleGuid, 5, ItemContainerGuid: boxGuid)));
        var moved = await ProcessAsync(provider, Envelope(
            InboxMessageTypes.ArticleItemEventMoved, new InboxStockEventPayload(articleGuid, 2, FromItemContainerGuid: boxGuid, ToItemContainerGuid: otherBoxGuid)));
        var deleted = await ProcessAsync(provider, Envelope(
            InboxMessageTypes.ArticleItemEventDeleted, new InboxStockEventPayload(articleGuid, 1, ItemContainerGuid: otherBoxGuid)));

        Assert.Equal(InboxOutcome.Processed, moved.Outcome);
        Assert.Equal(InboxOutcome.Processed, deleted.Outcome);
        Assert.Equal(
            new[] { ItemEventType.StockAdded, ItemEventType.StockMovedTo, ItemEventType.StockMovedFrom, ItemEventType.StockRemoved }.Order(),
            (await StockEventsAsync()).Select(e => e.ItemEventType).Order());
    }

    [Fact]
    public async Task ARepeatedMessageId_ShouldBeAppliedOnce()
    {
        await using var provider = BuildProvider();
        var envelope = Envelope(
            InboxMessageTypes.ArticleItemEventCreated, new InboxStockEventPayload(articleGuid, 5, ItemContainerGuid: boxGuid));

        var first = await ProcessAsync(provider, envelope);
        var second = await ProcessAsync(provider, envelope);

        Assert.Equal(InboxOutcome.Processed, first.Outcome);
        Assert.Equal(InboxOutcome.Duplicate, second.Outcome);
        Assert.Single(await StockEventsAsync());
    }

    [Fact]
    public async Task AMessageRedeliveredAfterTheChangeCommittedButBeforeItWasMarkedProcessed_ShouldNotApplyTheChangeTwice()
    {
        await using var provider = BuildProvider();
        var envelope = Envelope(
            InboxMessageTypes.ArticleItemEventCreated, new InboxStockEventPayload(articleGuid, 5, ItemContainerGuid: boxGuid));

        await ProcessAsync(provider, envelope);

        // The worker crashed after the command committed and before the row was marked processed.
        await using (var context = postgres.CreateContext())
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE inbox_messages SET status = 1, processed_at = NULL WHERE message_id = {envelope.MessageId}");
        }

        var again = await ProcessAsync(provider, envelope);

        Assert.Equal(InboxOutcome.Processed, again.Outcome);
        Assert.Single(await StockEventsAsync());
        Assert.Equal(InboxMessageStatus.Processed, (await RowAsync(envelope.MessageId)).Status);
    }

    [Fact]
    public async Task AnUnknownActor_ShouldBeRejectedAndRecordedAsFailed()
    {
        await using var provider = BuildProvider();
        var envelope = Envelope(
            InboxMessageTypes.ArticleItemEventCreated,
            new InboxStockEventPayload(articleGuid, 5, ItemContainerGuid: boxGuid),
            actor: Guid.NewGuid());

        var result = await ProcessAsync(provider, envelope);

        Assert.Equal(InboxOutcome.Rejected, result.Outcome);
        Assert.Empty(await StockEventsAsync());
        Assert.Equal(InboxMessageStatus.Failed, (await RowAsync(envelope.MessageId)).Status);
    }

    [Fact]
    public async Task AnInactiveActor_ShouldBeRejected()
    {
        await using (var context = postgres.CreateContext())
        {
            var actor = await context.Actors.SingleAsync(a => a.Guid == actorGuid);
            actor.Deactivate();

            await context.SaveChangesAsync();
        }

        await using var provider = BuildProvider();
        var envelope = Envelope(
            InboxMessageTypes.ArticleItemEventCreated, new InboxStockEventPayload(articleGuid, 5, ItemContainerGuid: boxGuid));

        var result = await ProcessAsync(provider, envelope);

        Assert.Equal(InboxOutcome.Rejected, result.Outcome);
        Assert.Empty(await StockEventsAsync());
    }

    [Fact]
    public async Task AnActorWithoutThePermission_ShouldBeRejectedLikeTheApi()
    {
        await using var provider = BuildProvider();
        var envelope = Envelope(
            InboxMessageTypes.ArticleItemEventCreated,
            new InboxStockEventPayload(articleGuid, 5, ItemContainerGuid: boxGuid),
            actor: actorWithoutPermissionGuid);

        var result = await ProcessAsync(provider, envelope);

        Assert.Equal(InboxOutcome.Rejected, result.Outcome);
        Assert.Empty(await StockEventsAsync());
        var row = await RowAsync(envelope.MessageId);
        Assert.Equal(InboxMessageStatus.Failed, row.Status);
        Assert.False(string.IsNullOrEmpty(row.Error));
    }

    [Fact]
    public async Task ADomainRuleViolation_ShouldBeRejected()
    {
        await using var provider = BuildProvider();
        // A creation needs a container.
        var envelope = Envelope(InboxMessageTypes.ArticleItemEventCreated, new InboxStockEventPayload(articleGuid, 5));

        var result = await ProcessAsync(provider, envelope);

        Assert.Equal(InboxOutcome.Rejected, result.Outcome);
        Assert.Empty(await StockEventsAsync());
    }

    [Fact]
    public async Task AnUnknownMessageTypeOrAnEmptyPayload_ShouldBeRejected()
    {
        await using var provider = BuildProvider();

        var unknown = await ProcessAsync(provider, Envelope("Nope", new { }));
        var empty = await ProcessAsync(
            provider,
            new InboxEnvelope(actorGuid, Guid.NewGuid(), InboxMessageTypes.ArticleItemEventCreated, DateTimeOffset.UtcNow, default));

        Assert.Equal(InboxOutcome.Rejected, unknown.Outcome);
        Assert.Equal(InboxOutcome.Rejected, empty.Outcome);
    }

    [Fact]
    public async Task AnItemLostAndAnItemFoundMessage_ShouldChangeOnlyTheStatus()
    {
        Guid itemGuid;
        Guid ownBoxGuid;

        await using (var context = postgres.CreateContext())
        {
            var widget = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"));
            var boxArticle = Article.NewArticleContainer(new Name($"Own box {Guid.NewGuid()}"));
            context.Articles.AddRange(widget, boxArticle);
            var ownBox = Item.CreateItem(boxArticle);
            var item = Item.CreateItem(widget);
            item.PlaceInsideContainer(ownBox);

            context.Items.AddRange(ownBox, item);
            ownBoxGuid = ownBox.Guid;
            await context.SaveChangesAsync();
            itemGuid = item.Guid;
        }

        await using var provider = BuildProvider();

        var lost = await ProcessAsync(provider, Envelope(InboxMessageTypes.ItemLost, new InboxItemLostPayload(itemGuid)));

        Assert.Equal(InboxOutcome.Processed, lost.Outcome);
        await using (var context = postgres.CreateContext())
        {
            var item = await context.Items.AsNoTracking().SingleAsync(i => i.Guid == itemGuid);
            Assert.Equal(ItemStatus.Lost, item.Status);
            // The item keeps its container when lost.
            Assert.Equal(ownBoxGuid, item.ParentItemContainerGuid);
        }

        var found = await ProcessAsync(provider, Envelope(InboxMessageTypes.ItemFound, new InboxItemFoundPayload(itemGuid)));

        Assert.Equal(InboxOutcome.Processed, found.Outcome);
        await using (var context = postgres.CreateContext())
        {
            var item = await context.Items.AsNoTracking().SingleAsync(i => i.Guid == itemGuid);
            Assert.NotEqual(ItemStatus.Lost, item.Status);
            Assert.Equal(ownBoxGuid, item.ParentItemContainerGuid);
        }
    }

    [Fact]
    public async Task APurge_ShouldDeleteOnlyFinishedMessagesOlderThanTheCutoff()
    {
        await using var provider = BuildProvider();
        var done = Envelope(InboxMessageTypes.ArticleItemEventCreated, new InboxStockEventPayload(articleGuid, 1, ItemContainerGuid: boxGuid));
        await ProcessAsync(provider, done);

        await using var context = postgres.CreateContext();
        var pendingId = Guid.NewGuid();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO inbox_messages (message_id, actor_guid, message_type, status, received_at) VALUES ({pendingId}, {actorGuid}, 'ItemLost', 1, now() - interval '30 days')");

        await using var scope = provider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<Fargo.Application.Inbox.IInboxMessageRepository>();

        Assert.Equal(0, await repository.PurgeAsync(DateTimeOffset.UtcNow.AddDays(-1)));

        var purged = await repository.PurgeAsync(DateTimeOffset.UtcNow.AddMinutes(1));

        Assert.True(purged >= 1);
        Assert.False(await context.InboxMessages.AnyAsync(m => m.MessageId == done.MessageId));
        Assert.True(await context.InboxMessages.AnyAsync(m => m.MessageId == pendingId));
    }
}
