using Fargo.Application.IntegrationEvents;
using Fargo.Core.Common;
using Fargo.Core.Entities.Actors;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Entities.UserGroups;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Outbox;
using Fargo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Text.Json;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Outbox;

public class OutboxSaveChangesInterceptorTests
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static readonly Guid Caller = Guid.Parse("ca110000-0000-4000-8000-0000000000ca");

    private readonly string databaseName = Guid.NewGuid().ToString();
    private readonly FailingSaveInterceptor failingSave = new();

    private OutboxEventOptions options = new();
    private Guid? caller;

    private FargoDbContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<FargoDbContext>()
            .UseInMemoryDatabase(databaseName)
            // The failing interceptor runs after the outbox interceptor, so it simulates a save that fails once the
            // messages are queued.
            .AddInterceptors(new OutboxSaveChangesInterceptor(TimeProvider.System, options, () => caller), failingSave)
            .Options;

        return new FargoDbContext(builder);
    }

    private async Task<List<OutboxMessage>> ReadOutboxAsync()
    {
        await using var context = CreateContext();

        return await context.OutboxMessages.OrderBy(m => m.Sequence).ToListAsync();
    }

    private static IntegrationEventMessage Read(OutboxMessage message)
        => JsonSerializer.Deserialize<IntegrationEventMessage>(message.Body, IntegrationEventJson.Options)!;

    private async Task<Article> SaveArticleAsync(Article? article = null)
    {
        await using var context = CreateContext();

        article ??= Article.NewArticle(new Name("Widget"));
        context.Articles.Add(article);
        context.ArticleEvents.Add(ArticleEvent.NewCreatedEvent(article, Instant, Actor));
        await context.SaveChangesAsync();

        return article;
    }

    private async Task<Partition> SaveBranchPartitionAsync()
    {
        await using var context = CreateContext();

        var global = await context.Partitions.SingleOrDefaultAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid)
            ?? Partition.CreateGlobalPartition(new Name("Global"));
        var branch = Partition.CreatePartition(new Name("Branch"), global);
        context.Partitions.Add(branch);
        await context.SaveChangesAsync();

        return branch;
    }

    [Fact]
    public async Task AStoredEvent_ShouldQueueOneMessageWithTheSameGuidTypeActorAndInstant()
    {
        var article = Article.NewArticle(new Name("Widget"));
        await using (var context = CreateContext())
        {
            context.Articles.Add(article);
            var created = ArticleEvent.NewCreatedEvent(article, Instant, Actor);
            context.ArticleEvents.Add(created);
            await context.SaveChangesAsync();

            var stored = Assert.Single(await ReadOutboxAsync());
            Assert.Equal(created.Guid, stored.EventId);
            Assert.Equal(IntegrationEventTypes.ArticleCreated, stored.EventType);
            Assert.Equal(article.Guid, stored.AggregateGuid);
            Assert.Equal(Actor, stored.ActorGuid);
            Assert.Equal(Instant, stored.OccurredAt);
            Assert.Equal(IntegrationEventMessage.SchemaVersion, stored.SchemaVersion);
            Assert.Null(stored.ProcessedAt);

            var message = Read(stored);
            Assert.Equal(IntegrationEntityTypes.Article, message.EntityType);
            Assert.Equal(article.Guid, message.EntityGuid);
            Assert.Equal([FargoCoreWellKnowGuids.GlobalPartitionGuid], message.PartitionGuids);
            Assert.Null(message.Data);
        }
    }

    [Fact]
    public async Task AChangeWithoutAStoredEvent_ShouldQueueNothing()
    {
        var article = await SaveArticleAsync();

        await using (var context = CreateContext())
        {
            var loaded = await context.Articles.SingleAsync(a => a.Guid == article.Guid);
            loaded.Name = new Name("Renamed");
            await context.SaveChangesAsync();
        }

        Assert.Single(await ReadOutboxAsync());
    }

    [Fact]
    public async Task AnEdit_ShouldCarryTheChangedFieldsAndTheStoredPartitions()
    {
        var article = await SaveArticleAsync();

        await using (var context = CreateContext())
        {
            // Partitions are not included: they must come from the database.
            var loaded = await context.Articles.SingleAsync(a => a.Guid == article.Guid);
            loaded.Name = new Name("Renamed");
            context.ArticleEvents.Add(ArticleEvent.NewEditedEvent(loaded, ["name"], Instant, Actor));
            await context.SaveChangesAsync();
        }

        var edited = Read((await ReadOutboxAsync()).Last());

        Assert.Equal(IntegrationEventTypes.ArticleEdited, edited.EventType);
        Assert.Equal([FargoCoreWellKnowGuids.GlobalPartitionGuid], edited.PartitionGuids);
        Assert.Equal("name", edited.Data!["changedFields"]![0]!.GetValue<string>());
    }

    [Fact]
    public async Task APartitionChange_ShouldReportTheOldAndNewPartitions()
    {
        var article = await SaveArticleAsync();
        var branch = await SaveBranchPartitionAsync();

        await using (var context = CreateContext())
        {
            var loaded = await context.Articles.Include(a => a.Partitions).SingleAsync(a => a.Guid == article.Guid);
            loaded.AddPartition(await context.Partitions.SingleAsync(p => p.Guid == branch.Guid));
            context.ArticleEvents.Add(ArticleEvent.NewPartitionsChangedEvent(loaded, Instant, Actor));
            await context.SaveChangesAsync();
        }

        var added = Read((await ReadOutboxAsync()).Last());

        await using (var context = CreateContext())
        {
            var loaded = await context.Articles.Include(a => a.Partitions).SingleAsync(a => a.Guid == article.Guid);
            loaded.RemovePartition(branch.Guid);
            context.ArticleEvents.Add(ArticleEvent.NewPartitionsChangedEvent(loaded, Instant, Actor));
            await context.SaveChangesAsync();
        }

        var removed = Read((await ReadOutboxAsync()).Last());

        var both = new[] { FargoCoreWellKnowGuids.GlobalPartitionGuid, branch.Guid }.Order();
        Assert.Equal("article.partitions-changed", added.EventType);
        Assert.Equal(both, added.PartitionGuids);
        // The removed partition is still reported, so the actors that lost access are told.
        Assert.Equal(both, removed.PartitionGuids);
    }

    [Fact]
    public async Task ADeletedArticle_ShouldQueueArticleDeletedWithItsPartitionsAndTheCaller()
    {
        var article = await SaveArticleAsync();
        caller = Caller;

        await using (var context = CreateContext())
        {
            context.Articles.Remove(await context.Articles.SingleAsync(a => a.Guid == article.Guid));
            await context.SaveChangesAsync();
        }

        var stored = (await ReadOutboxAsync()).Last();
        var deleted = Read(stored);

        Assert.Equal(IntegrationEventTypes.ArticleDeleted, deleted.EventType);
        Assert.Equal(article.Guid, deleted.EntityGuid);
        Assert.Equal(Caller, deleted.ActorGuid);
        Assert.Equal(Caller, stored.ActorGuid);
        Assert.Equal([FargoCoreWellKnowGuids.GlobalPartitionGuid], deleted.PartitionGuids);
    }

    [Fact]
    public async Task ADeletionOutsideARequest_ShouldNameTheSystemActor()
    {
        var article = await SaveArticleAsync();

        await using (var context = CreateContext())
        {
            context.Articles.Remove(await context.Articles.SingleAsync(a => a.Guid == article.Guid));
            await context.SaveChangesAsync();
        }

        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, (await ReadOutboxAsync()).Last().ActorGuid);
    }

    [Fact]
    public async Task UserGroupAndPartitionEvents_ShouldBeScopedToTheirPartitions()
    {
        var branch = await SaveBranchPartitionAsync();
        var group = UserGroup.CreateUserGroup(new Nameid("editors"));

        await using (var context = CreateContext())
        {
            group.AddPartition(await context.Partitions.SingleAsync(p => p.Guid == branch.Guid));
            context.UserGroups.Add(group);
            context.UserGroupEvents.Add(UserGroupEvent.NewCreatedEvent(group, Instant, Actor));
            context.PartitionEvents.Add(PartitionEvent.NewEditedEvent(
                await context.Partitions.SingleAsync(p => p.Guid == branch.Guid), ["name"], Instant, Actor));
            await context.SaveChangesAsync();
        }

        var messages = (await ReadOutboxAsync()).Select(Read).ToList();

        var groupCreated = messages.Single(m => m.EventType == "user-group.created");
        Assert.Equal(group.Guid, groupCreated.EntityGuid);
        Assert.Equal(new[] { FargoCoreWellKnowGuids.GlobalPartitionGuid, branch.Guid }.Order(), groupCreated.PartitionGuids);

        var partitionEdited = messages.Single(m => m.EventType == "partition.edited");
        Assert.Equal([branch.Guid], partitionEdited.PartitionGuids);
    }

    [Fact]
    public async Task UserEvents_AndUserDeletion_ShouldUseTheActorPartitions()
    {
        var branch = await SaveBranchPartitionAsync();
        var user = Fargo.Core.Entities.Actors.Actor.NewUser(new Nameid("someone")).User!;

        await using (var context = CreateContext())
        {
            user.Actor.AddPartition(await context.Partitions.SingleAsync(p => p.Guid == branch.Guid));
            context.Users.Add(user);
            context.UserEvents.Add(UserEvent.NewCreatedEvent(user.Actor, Instant, Actor));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            context.Actors.Remove(await context.Actors.SingleAsync(a => a.Guid == user.ActorGuid));
            await context.SaveChangesAsync();
        }

        var messages = (await ReadOutboxAsync()).Select(Read).ToList();

        Assert.Equal(["user.created", "user.deleted"], messages.Select(m => m.EventType));
        Assert.All(messages, m => Assert.Contains(branch.Guid, m.PartitionGuids));
        Assert.All(messages, m => Assert.Equal(IntegrationEntityTypes.User, m.EntityType));
    }

    [Fact]
    public async Task StockEvents_ShouldNameTheArticleAndCarryTheMovement_ButOpeningBalancesNothing()
    {
        var sand = Article.NewArticle(new Name("Sand"), ArticleTrackingMode.Event);
        var bin = Item.CreateItem(Article.NewArticleContainer(new Name("Bin")));
        await SaveArticleAsync(sand);

        await using (var context = CreateContext())
        {
            context.Items.Add(bin);
            context.Attach(sand);
            context.ArticleItemEvents.Add(ArticleItemEvent.NewCreationEvent(sand, bin, Scalar.FromAmount(12.5), Instant, Actor));
            context.ArticleItemEvents.Add(ArticleItemEvent.NewOpeningBalanceEvent(sand.Guid, bin.Guid, 3, Instant));
            await context.SaveChangesAsync();
        }

        var stock = Read((await ReadOutboxAsync()).Single(m => m.EventType == IntegrationEventTypes.ItemCreated));

        Assert.Equal(IntegrationEntityTypes.Article, stock.EntityType);
        Assert.Equal(sand.Guid, stock.EntityGuid);
        Assert.Equal(12.5, stock.Data!["quantity"]!.GetValue<double>());
        Assert.Equal(bin.Guid, stock.Data["toItemContainerGuid"]!.GetValue<Guid>());
        Assert.Null(stock.Data["itemGuid"]);
        Assert.Equal(2, (await ReadOutboxAsync()).Count);
    }

    [Fact]
    public async Task DisabledEventTypes_ShouldNotBeQueued()
    {
        options = new OutboxEventOptions { DisabledEventTypes = ["article.*"] };

        await SaveArticleAsync();

        Assert.Empty(await ReadOutboxAsync());
    }

    [Theory]
    [InlineData("item.moved", "item.moved", false)]
    [InlineData("item.*", "item.created", false)]
    [InlineData("item.*", "item-group.created", true)]
    [InlineData("ITEM.MOVED", "item.moved", false)]
    [InlineData("article.created", "article.edited", true)]
    public void IsEnabled_ShouldMatchExactTypesAndEntityWildcards(string disabled, string eventType, bool expected)
        => Assert.Equal(expected, new OutboxEventOptions { DisabledEventTypes = [disabled] }.IsEnabled(eventType));

    [Fact]
    public async Task AFailedSave_ShouldPersistNoMessageAndNotDuplicateOnRetry()
    {
        await using var context = CreateContext();

        var article = Article.NewArticle(new Name("Widget"));
        context.Articles.Add(article);
        context.ArticleEvents.Add(ArticleEvent.NewCreatedEvent(article, Instant, Actor));

        failingSave.FailNextSave = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());

        Assert.Empty(await ReadOutboxAsync());

        await context.SaveChangesAsync();

        var message = Assert.Single(await ReadOutboxAsync());
        Assert.Equal(IntegrationEventTypes.ArticleCreated, message.EventType);
    }

    [Fact]
    public async Task ASynchronousSave_ShouldAlsoQueueEvents()
    {
        await using (var context = CreateContext())
        {
            var article = Article.NewArticle(new Name("Widget"));
            context.Articles.Add(article);
            context.ArticleEvents.Add(ArticleEvent.NewCreatedEvent(article, Instant, Actor));
            context.SaveChanges();
        }

        Assert.Single(await ReadOutboxAsync());
    }

    private sealed class FailingSaveInterceptor : SaveChangesInterceptor
    {
        public bool FailNextSave { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (FailNextSave)
            {
                FailNextSave = false;

                throw new InvalidOperationException("Simulated save failure.");
            }

            return ValueTask.FromResult(result);
        }
    }
}