using Fargo.Application.Commands.Retention;
using Fargo.Application.Persistence.Repositories;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Core.Settings;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// Retention is raw SQL and advisory locks, so compaction, the locks and the plain deletes are checked against
/// PostgreSQL.
/// </summary>
public class RetentionPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    public async Task InitializeAsync()
    {
        await using var context = postgres.CreateContext();

        if (!await context.Partitions.AnyAsync(p => p.Guid == FargoCoreWellKnowGuids.GlobalPartitionGuid))
        {
            context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));

            await context.SaveChangesAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static Scalar Qty(double amount) => Scalar.FromAmount(amount);

    private sealed record Stock(Guid ArticleGuid, Guid[] Containers);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>
    /// An event-tracked article in three containers, with <paramref name="count"/> random events one minute apart.
    /// </summary>
    private async Task<Stock> SeedRandomAsync(int seed, int count)
    {
        await using var context = postgres.CreateContext();
        var random = new Random(seed);
        var article = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var containers = Enumerable.Range(0, 3)
            .Select(i => Item.CreateItem(Article.NewArticleContainer(new Name($"Bin {i} {Guid.NewGuid()}"))))
            .ToArray();
        context.Articles.Add(article);

        context.Items.AddRange(containers);

        var stock = new double[containers.Length];

        for (var i = 0; i < count; i++)
        {
            var at = Start.AddMinutes(i);
            var c = random.Next(containers.Length);

            switch (random.Next(3))
            {
                case 0:
                    var created = random.Next(1, 50);
                    context.ItemEvents.AddRange(StockEvents.Added(article, containers[c], Qty(created), at, Actor));
                    stock[c] += created;
                    break;

                case 1 when stock[c] > 0:
                    var to = (c + 1 + random.Next(containers.Length - 1)) % containers.Length;
                    var moved = random.Next(1, (int)stock[c] + 1);
                    context.ItemEvents.AddRange(StockEvents.Moved(article, containers[c], containers[to], Qty(moved), at, Actor));
                    stock[c] -= moved;
                    stock[to] += moved;
                    break;

                default:
                    // Sometimes more than is there, so negative nets are exercised too.
                    var deleted = random.Next(1, 30);
                    context.ItemEvents.AddRange(StockEvents.Removed(article, containers[c], Qty(deleted), at, Actor));
                    stock[c] -= deleted;
                    break;
            }
        }

        await context.SaveChangesAsync();

        return new Stock(article.Guid, [.. containers.Select(c => c.Guid)]);
    }

    private async Task<double[]> InventoryAsync(Stock stock, DateTimeOffset? at)
    {
        await using var context = postgres.CreateContext();
        var articles = new ArticleRepository(context);
        var items = new ItemRepository(context);

        var values = new List<double> { (await articles.GetEventInventoryInfoByGuidAsync(stock.ArticleGuid, at: at)).Active };

        foreach (var container in stock.Containers)
        {
            var inContainer = await items.GetEventInventoryInfoByGuidAsync(
                container, [stock.ArticleGuid], includeDescendents: false, at: at);

            values.Add(inContainer.SingleOrDefault()?.TotalCount ?? 0);
        }

        return [.. values];
    }

    private async Task<Application.Dtos.Retention.ArticleStockCompactionDto> CompactAsync(Guid articleGuid, DateTimeOffset cutoff)
    {
        await using var context = postgres.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();

        var handler = new CompactArticleStockCommandHandler(
            new ItemStockHistoryRepository(context),
            new ItemEventRepository(context),
            new FixedClock(cutoff + Retention),
            NullLogger<CompactArticleStockCommandHandler>.Instance);

        var result = await handler.HandleAsync(new CompactArticleStockCommand(articleGuid, cutoff, Retention));

        await context.SaveChangesAsync();

        await transaction.CommitAsync();

        return result;
    }

    private async Task<int> CountStockEventsAsync(Guid articleGuid)
    {
        await using var context = postgres.CreateContext();

        return await context.ItemEvents.CountAsync(e => e.ArticleGuid == articleGuid && e.StockEffect != null);
    }

    // The stock events a compaction at the cutoff replaces: every one before it, earlier opening balances excluded.
    private async Task<int> CountStockEventsBeforeAsync(Guid articleGuid, DateTimeOffset cutoff)
    {
        await using var context = postgres.CreateContext();

        return await context.ItemEvents.CountAsync(e =>
            e.ArticleGuid == articleGuid
            && e.StockEffect != null
            && e.ItemEventType != ItemEventType.StockOpeningBalance
            && e.OccurredAt < cutoff);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1234)]
    public async Task Compaction_KeepsTheStockAtEveryInstantFromTheCutoffOn(int seed)
    {
        var stock = await SeedRandomAsync(seed, 60);
        var cutoff = Start.AddMinutes(35);
        DateTimeOffset?[] instants = [null, cutoff, cutoff.AddMinutes(1), cutoff.AddMinutes(10), Start.AddMinutes(59)];

        var before = new List<double[]>();
        foreach (var instant in instants)
        {
            before.Add(await InventoryAsync(stock, instant));
        }

        var replaced = await CountStockEventsBeforeAsync(stock.ArticleGuid, cutoff);

        var result = await CompactAsync(stock.ArticleGuid, cutoff);

        Assert.Equal(replaced, result.CompactedEventCount);

        for (var i = 0; i < instants.Length; i++)
        {
            Assert.Equal(before[i], await InventoryAsync(stock, instants[i]));
        }

        await using var context = postgres.CreateContext();
        var balances = await context.ItemEvents.AsNoTracking()
            .Where(e => e.ArticleGuid == stock.ArticleGuid && e.ItemEventType == ItemEventType.StockOpeningBalance)
            .ToListAsync();
        Assert.Equal(result.OpeningBalanceCount, balances.Count);
        Assert.All(balances, b =>
        {
            Assert.Equal(cutoff, b.OccurredAt);
            Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, b.ActorGuid);
        });
        Assert.False(await context.ItemEvents.AnyAsync(e => e.ArticleGuid == stock.ArticleGuid && e.OccurredAt < cutoff));

        var compaction = await context.ArticleItemEventCompactions.AsNoTracking().SingleAsync(c => c.ArticleGuid == stock.ArticleGuid);
        Assert.Equal(cutoff, compaction.CompactedThrough);
        Assert.Equal(replaced, compaction.CompactedEventCount);
    }

    [Fact]
    public async Task Compaction_LeavesNoOrphanBaseRows()
    {
        var stock = await SeedRandomAsync(3, 20);

        await CompactAsync(stock.ArticleGuid, Start.AddMinutes(10));

        await using var context = postgres.CreateContext();
        var orphans = await context.Database.SqlQuery<int>($"""
            SELECT count(*)::integer AS "Value"
            FROM events AS event
            WHERE event.event_type = {(int)EventType.Container}
              AND NOT EXISTS (SELECT 1 FROM item_events AS item_event WHERE item_event.guid = event.guid)
            """).SingleAsync();
        Assert.Equal(0, orphans);
    }

    [Fact]
    public async Task ARepeatedRunWithTheSameCutoff_WritesNothing()
    {
        var stock = await SeedRandomAsync(5, 30);
        var cutoff = Start.AddMinutes(20);
        await CompactAsync(stock.ArticleGuid, cutoff);
        var events = await CountStockEventsAsync(stock.ArticleGuid);

        var again = await CompactAsync(stock.ArticleGuid, cutoff);

        Assert.True(again.Skipped);
        Assert.Equal(events, await CountStockEventsAsync(stock.ArticleGuid));
    }

    [Fact]
    public async Task ALaterRun_FoldsTheEarlierBalancesAndKeepsTheStock()
    {
        var stock = await SeedRandomAsync(9, 40);
        var firstReplaced = await CountStockEventsBeforeAsync(stock.ArticleGuid, Start.AddMinutes(10));
        await CompactAsync(stock.ArticleGuid, Start.AddMinutes(10));
        var before = await InventoryAsync(stock, null);
        var secondReplaced = await CountStockEventsBeforeAsync(stock.ArticleGuid, Start.AddMinutes(30));

        var result = await CompactAsync(stock.ArticleGuid, Start.AddMinutes(30));

        Assert.Equal(secondReplaced, result.CompactedEventCount);
        Assert.Equal(before, await InventoryAsync(stock, null));

        await using var context = postgres.CreateContext();
        var compaction = await context.ArticleItemEventCompactions.AsNoTracking().SingleAsync(c => c.ArticleGuid == stock.ArticleGuid);
        Assert.Equal(firstReplaced + secondReplaced, compaction.CompactedEventCount);
        Assert.False(await context.ItemEvents.AnyAsync(e => e.ArticleGuid == stock.ArticleGuid && e.OccurredAt < Start.AddMinutes(30)));
    }

    [Fact]
    public async Task TwoConcurrentRuns_ProduceOneSetOfBalances()
    {
        var stock = await SeedRandomAsync(11, 40);
        var cutoff = Start.AddMinutes(25);
        var before = await InventoryAsync(stock, null);

        var results = await Task.WhenAll(CompactAsync(stock.ArticleGuid, cutoff), CompactAsync(stock.ArticleGuid, cutoff));

        Assert.Single(results, r => r.Skipped);
        Assert.Equal(before, await InventoryAsync(stock, null));

        await using var context = postgres.CreateContext();
        Assert.Equal(1, await context.ArticleItemEventCompactions.CountAsync(c => c.ArticleGuid == stock.ArticleGuid));
        Assert.Equal(
            results.Single(r => !r.Skipped).OpeningBalanceCount,
            await context.ItemEvents.CountAsync(e => e.ArticleGuid == stock.ArticleGuid && e.ItemEventType == ItemEventType.StockOpeningBalance));
    }

    [Fact]
    public async Task AWriterWaitsForACompactionAndThenSeesTheNewHorizon()
    {
        var stock = await SeedRandomAsync(13, 10);
        var cutoff = Start.AddMinutes(5);

        await using var compactor = postgres.CreateContext();
        await using var compaction = await compactor.Database.BeginTransactionAsync();
        await new ItemStockHistoryRepository(compactor).AcquireArticleStockLockAsync(stock.ArticleGuid, exclusive: true);

        var writer = Task.Run(async () =>
        {
            await using var context = postgres.CreateContext();
            await using var transaction = await context.Database.BeginTransactionAsync();
            var repository = new ItemStockHistoryRepository(context);
            await repository.AcquireArticleStockLockAsync(stock.ArticleGuid, exclusive: false);

            return await repository.GetHorizonAsync(stock.ArticleGuid);
        });

        await Task.Delay(500);
        Assert.False(writer.IsCompleted);

        compactor.ArticleItemEventCompactions.Add(ArticleItemEventCompaction.New(stock.ArticleGuid, cutoff, 0, Retention, cutoff));

        await compactor.SaveChangesAsync();

        await compaction.CommitAsync();

        Assert.Equal(cutoff, await writer);
    }

    [Fact]
    public async Task WritersDoNotWaitForEachOther()
    {
        var stock = await SeedRandomAsync(17, 1);

        await using var first = postgres.CreateContext();
        await using var firstTransaction = await first.Database.BeginTransactionAsync();
        await new ItemStockHistoryRepository(first).AcquireArticleStockLockAsync(stock.ArticleGuid, exclusive: false);

        var second = Task.Run(async () =>
        {
            await using var context = postgres.CreateContext();
            await using var transaction = await context.Database.BeginTransactionAsync();
            await new ItemStockHistoryRepository(context).AcquireArticleStockLockAsync(stock.ArticleGuid, exclusive: false);
        });

        Assert.Same(second, await Task.WhenAny(second, Task.Delay(TimeSpan.FromSeconds(5))));
    }

    [Fact]
    public async Task PlainItemRetention_DeletesOnlyTheEventsOfEntityTrackedItems()
    {
        var stock = await SeedRandomAsync(19, 5);
        Guid itemEventGuid;
        await using (var context = postgres.CreateContext())
        {
            var item = Item.CreateItem(Article.NewArticle(new Name($"Tool {Guid.NewGuid()}")));
            var itemEvent = ArticleItemEvent.NewItemCreatedEvent(item, Start, Actor);
            context.Items.Add(item);

            context.ArticleItemEvents.Add(itemEvent);

            await context.SaveChangesAsync();
            itemEventGuid = itemEvent.Guid;
        }

        var stockEvents = await CountStockEventsAsync(stock.ArticleGuid);

        await using var check = postgres.CreateContext();
        var deleted = await new RetentionRepository(check).DeleteEventsBeforeAsync(EventType.Item, Start.AddDays(1), 1000);

        Assert.True(deleted >= 1);
        Assert.False(await check.Events.AnyAsync(e => e.Guid == itemEventGuid));
        Assert.Equal(stockEvents, await CountStockEventsAsync(stock.ArticleGuid));
    }

    [Fact]
    public async Task ItemEventRetention_KeepsTheStockEventsOfEventTrackedArticles()
    {
        var stock = await SeedRandomAsync(23, 5);
        Guid historyGuid;
        await using (var context = postgres.CreateContext())
        {
            var item = Item.CreateItem(Article.NewArticle(new Name($"Tool {Guid.NewGuid()}")));
            var history = ItemEvent.NewCreatedEvent(item, Start, Actor);
            context.Items.Add(item);

            context.ItemEvents.Add(history);

            await context.SaveChangesAsync();
            historyGuid = history.Guid;
        }

        var stockEvents = await CountStockEventsAsync(stock.ArticleGuid);

        await using var check = postgres.CreateContext();
        var deleted = await new RetentionRepository(check).DeleteEventsBeforeAsync(EventType.Container, Start.AddDays(1), 1000);

        Assert.True(deleted >= 1);
        Assert.False(await check.Events.AnyAsync(e => e.Guid == historyGuid));
        Assert.Equal(stockEvents, await CountStockEventsAsync(stock.ArticleGuid));
    }

    [Fact]
    public async Task TheJobLock_IsHeldByOneInstanceAtATime()
    {
        await using var first = postgres.CreateContext();
        await using var second = postgres.CreateContext();

        var held = await new RetentionRepository(first).TryAcquireJobLockAsync(RetentionJob.AuditLogs);
        Assert.NotNull(held);
        Assert.Null(await new RetentionRepository(second).TryAcquireJobLockAsync(RetentionJob.AuditLogs));

        await held!.DisposeAsync();

        await using var again = await new RetentionRepository(second).TryAcquireJobLockAsync(RetentionJob.AuditLogs);
        Assert.NotNull(again);
    }

    [Fact]
    public async Task Settings_AllowOneGeneralValueAndOneValuePerScope()
    {
        await using (var context = postgres.CreateContext())
        {
            await context.Settings.ExecuteDeleteAsync();
            context.Settings.AddRange(
                Setting.New(SettingKey.EventRetention, null, Retention, Start, Actor),
                Setting.New(SettingKey.EventRetention, EventType.Article, Retention, Start, Actor));

            await context.SaveChangesAsync();
        }

        await using (var context = postgres.CreateContext())
        {
            var general = await new SettingRepository(context).GetAsync(SettingKey.EventRetention, null);
            Assert.NotNull(general);
            Assert.Equal(Retention, general!.Value);

            context.Settings.Add(Setting.New(SettingKey.EventRetention, null, Retention, Start, Actor));
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        await using (var context = postgres.CreateContext())
        {
            context.Settings.Add(Setting.New(SettingKey.EventRetention, EventType.Article, Retention, Start, Actor));
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }
}
