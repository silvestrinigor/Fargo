using Fargo.Application.Common.Paging;
using Fargo.Application.IntegrationEvents;
using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// A lost item keeps its container, so every stock, mass and volume query must exclude it by status. These checks run
/// against PostgreSQL because that is where those queries, the containment-history trigger and the metrics trigger
/// live.
/// </summary>
public class LostItemsPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Instant = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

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

    private static Item Box(double? maxKilograms = null)
        => Item.CreateItem(Article.NewArticleContainer(
            new Name($"Box {Guid.NewGuid()}"), maxKilograms is { } kg ? Mass.FromKilograms(kg) : null));

    private static Item Thing(double kilograms)
    {
        var article = Article.NewArticle(new Name($"Thing {Guid.NewGuid()}"));
        article.SetMetrics(Mass.FromKilograms(kilograms), null, null, null);

        return Item.CreateItem(article);
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = postgres.CreateContext();

        context.AddRange(entities);

        await context.SaveChangesAsync();
    }

    private async Task AddToAsync(Item container, params Item[] items)
    {
        await using var context = postgres.CreateContext();

        var parent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == container.Guid);

        foreach (var item in items)
        {
            item.PlaceInsideContainer(parent);
        }

        context.Items.AddRange(items);

        await context.SaveChangesAsync();
    }

    private async Task MarkLostAsync(Item item)
    {
        await using var context = postgres.CreateContext();

        var loaded = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == item.Guid);

        loaded.MarkLost();
        var now = DateTimeOffset.UtcNow;
        var correlationGuid = Guid.NewGuid();

        context.ItemEvents.Add(ItemEvent.NewLostEvent(loaded, now, Actor, correlationGuid));

        if (loaded.ParentItemContainerGuid is { } parentGuid)
        {
            context.StockEvents.Add(StockEvent.NewItemStockLostEvent(loaded, parentGuid, correlationGuid, now, Actor));
        }

        await context.SaveChangesAsync();
    }

    private async Task MarkFoundAsync(Item item)
    {
        await using var context = postgres.CreateContext();

        var loaded = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == item.Guid);

        loaded.MarkFound();
        var now = DateTimeOffset.UtcNow;
        var correlationGuid = Guid.NewGuid();

        context.ItemEvents.Add(ItemEvent.NewFoundEvent(loaded, now, Actor, correlationGuid));

        if (loaded.ParentItemContainerGuid is { } parentGuid)
        {
            context.StockEvents.Add(StockEvent.NewItemStockFoundEvent(loaded, parentGuid, correlationGuid, now, Actor));
        }

        await context.SaveChangesAsync();
    }

    private async Task<double> InventoryAsync(Item container, Item item)
    {
        await using var context = postgres.CreateContext();

        var repository = new ItemRepository(context);

        var containers = await repository.GetContainedDescendantGuidsAsync(container.Guid, includeRoot: true);

        var inventory = await repository.GetInventoryInfoByGuidAsync(containers, [item.ArticleGuid]);

        return inventory.Sum(i => i.TotalCount);
    }

    // The containment history is stamped by the database clock, which can differ from this machine's clock.
    private async Task<DateTimeOffset> DatabaseNowAsync()
    {
        await using var context = postgres.CreateContext();

        return await context.Database
            .SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"")
            .SingleAsync();
    }

    private async Task<double> MassAsync(Item container)
    {
        await using var context = postgres.CreateContext();

        return (await new ItemRepository(context).GetContentsMassAsync(container.Guid, includeDescendants: true)).Total.Kilograms;
    }

    [Fact]
    public async Task ALostItem_KeepsItsContainer_WithItsStatus()
    {
        var box = Box();
        var tool = Thing(1);
        await SaveAsync(box);

        await AddToAsync(box, tool);

        await MarkLostAsync(tool);

        await using var context = postgres.CreateContext();
        var saved = await context.Items.AsNoTracking().SingleAsync(i => i.Guid == tool.Guid);

        Assert.Equal(ItemStatus.Lost, saved.Status);
        Assert.Equal(box.Guid, saved.ParentItemContainerGuid);

        Assert.Single(await context.ItemEvents.AsNoTracking().Where(e => e.ItemGuid == tool.Guid && e.ItemEventType == ItemEventType.Lost).ToListAsync());

        // The container records the loss as history: it never counts as stock.
        var stockLost = await context.StockEvents.AsNoTracking().SingleAsync(e => e.ContainerGuid == box.Guid && e.StockEventType == StockEventType.StockLost);
        Assert.Equal(tool.ArticleGuid, stockLost.ArticleGuid);
        Assert.Equal(StockEffect.Decrease, stockLost.StockEffect);
    }

    [Fact]
    public async Task ALostItem_IsInNoInventoryAndTakesNoCapacity_UntilItIsFound()
    {
        var box = Box();
        var tool = Thing(3);
        await SaveAsync(box);

        await AddToAsync(box, tool);

        Assert.Equal(1, await InventoryAsync(box, tool));
        Assert.Equal(3, await MassAsync(box), 6);

        await MarkLostAsync(tool);

        Assert.Equal(0, await InventoryAsync(box, tool));
        Assert.Equal(0, await MassAsync(box), 6);

        await MarkFoundAsync(tool);

        Assert.Equal(1, await InventoryAsync(box, tool));
        Assert.Equal(3, await MassAsync(box), 6);
    }

    [Fact]
    public async Task TheInventoryAtAnInstant_StillShowsTheItem_BeforeItWasLostAndNotAfter()
    {
        var box = Box();
        var tool = Thing(1);
        await SaveAsync(box);

        await AddToAsync(box, tool);

        await Task.Delay(100);
        var beforeLoss = await DatabaseNowAsync();
        await Task.Delay(100);

        await MarkLostAsync(tool);

        await Task.Delay(100);
        var afterLoss = await DatabaseNowAsync();
        await Task.Delay(100);

        await MarkFoundAsync(tool);

        await using var context = postgres.CreateContext();
        var repository = new ItemRepository(context);

        var before = await repository.GetInventoryInfoByGuidAtInstantAsync(box.Guid, beforeLoss, [tool.ArticleGuid]);
        var during = await repository.GetInventoryInfoByGuidAtInstantAsync(box.Guid, afterLoss, [tool.ArticleGuid]);
        var now = await repository.GetInventoryInfoByGuidAtInstantAsync(box.Guid, await DatabaseNowAsync(), [tool.ArticleGuid]);

        Assert.Equal(1, before.Sum(i => i.TotalCount));
        Assert.Equal(0, during.Sum(i => i.TotalCount));
        Assert.Equal(1, now.Sum(i => i.TotalCount));
    }

    [Fact]
    public async Task ALostItem_CanBeMovedAndKeepsItsLostStatus()
    {
        var box = Box();
        var other = Box();
        var tool = Thing(1);
        await SaveAsync(box, other);

        await AddToAsync(box, tool);

        await MarkLostAsync(tool);

        await using (var context = postgres.CreateContext())
        {
            var loaded = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == tool.Guid);
            var destination = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == other.Guid);
            loaded.PlaceInsideContainer(destination);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();
        var moved = await read.Items.AsNoTracking().SingleAsync(i => i.Guid == tool.Guid);

        Assert.Equal(other.Guid, moved.ParentItemContainerGuid);
        Assert.Equal(ItemStatus.Lost, moved.Status);
        Assert.Equal(0, await InventoryAsync(other, tool));
    }

    [Fact]
    public async Task TheListHidesLostItemsByDefault_AndShowsThemWhenAsked()
    {
        var box = Box();
        var tool = Thing(1);
        var other = Thing(1);
        await SaveAsync(box);

        await AddToAsync(box, tool, other);

        await MarkLostAsync(tool);

        await using var context = postgres.CreateContext();
        var repository = new ItemRepository(context);

        var defaultList = await repository.GetManyInfoOrderedByGuidAsync(new Pagination());
        var lost = await repository.GetManyInfoOrderedByGuidAsync(new Pagination(), status: ItemStatus.Lost);

        Assert.DoesNotContain(defaultList.Items, i => i.Guid == tool.Guid);
        Assert.Contains(defaultList.Items, i => i.Guid == other.Guid);

        var dto = Assert.Single(lost.Items, i => i.Guid == tool.Guid);
        Assert.Equal(ItemStatus.Lost, dto.Status);
        Assert.Equal(box.Guid, dto.ParentContainerGuid);
    }

    [Fact]
    public async Task LostAndFoundStock_LeavesAndEntersTheContainer()
    {
        var box = Box();
        var sand = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        sand.SetMetrics(Mass.FromKilograms(2), null, null, null);

        await SaveAsync(sand, box);

        await using (var context = postgres.CreateContext())
        {
            var loadedSand = await context.Articles.SingleAsync(a => a.Guid == sand.Guid);
            var loadedBox = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == box.Guid);

            context.StockEvents.AddRange([
                .. StockEvents.Added(loadedSand, loadedBox, Scalar.FromAmount(10), Instant, Actor),
                .. StockEvents.Lost(loadedSand, loadedBox, Scalar.FromAmount(4), Instant.AddMinutes(1), Actor),
                .. StockEvents.Found(loadedSand, loadedBox, Scalar.FromAmount(1), Instant.AddMinutes(2), Actor)]);

            await context.SaveChangesAsync();
        }

        // 10 created, 4 lost, 1 found: 7 units of 2 kg.
        Assert.Equal(14, await MassAsync(box), 6);

        await using var read = postgres.CreateContext();
        var inventory = await new ItemRepository(read).GetEventInventoryInfoByGuidAsync(box.Guid, [sand.Guid]);

        Assert.Equal(7, inventory.Single().TotalCount);
    }

    [Fact]
    public async Task LostAndFoundEvents_ReachTheOutbox_AsItemLostAndItemFound()
    {
        var box = Box();
        var tool = Thing(1);
        await SaveAsync(box);

        await AddToAsync(box, tool);

        await MarkLostAsync(tool);

        await MarkFoundAsync(tool);

        await using var context = postgres.CreateContext();
        var messages = await context.OutboxMessages.AsNoTracking()
            .Where(m => m.AggregateGuid == tool.Guid)
            .OrderBy(m => m.Sequence)
            .ToListAsync();

        var types = messages.Select(m => m.EventType).ToList();
        Assert.Contains("item.lost", types);
        Assert.Contains("item.found", types);

        var lost = JsonSerializer.Deserialize<IntegrationEventMessage>(
            messages.Single(m => m.EventType == "item.lost").Body, IntegrationEventJson.Options)!;
        Assert.Equal(box.Guid.ToString(), lost.Data!["fromItemContainerGuid"]!.GetValue<string>());
        Assert.Equal(Actor, lost.ActorGuid);
    }

    [Fact]
    public async Task ExistingItems_AreActive_AndTheStatusTypesAreSeeded()
    {
        await using var context = postgres.CreateContext();

        var names = await context.Database
            .SqlQuery<string>($"SELECT name AS \"Value\" FROM item_status_types ORDER BY id")
            .ToListAsync();

        Assert.Equal(["Active", "Lost", "Consumed"], names);

        var item = Thing(1);
        await SaveAsync(item);

        await using var check = postgres.CreateContext();
        Assert.Equal(ItemStatus.Active, (await check.Items.AsNoTracking().SingleAsync(i => i.Guid == item.Guid)).Status);
    }

    // Items of one shared article, so the whole-article total can be checked across several of them.
    private static Article Widget()
    {
        var article = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"));
        article.SetMetrics(Mass.FromKilograms(1), null, null, null);

        return article;
    }

    private async Task<double> ArticleActiveAsync(Guid articleGuid)
    {
        await using var context = postgres.CreateContext();

        return (await new ArticleRepository(context).GetInventoryInfoByGuidAsync(articleGuid)).Active;
    }

    private async Task<double> ArticleActiveInTreeAsync(Guid articleGuid, params Guid[] containers)
    {
        await using var context = postgres.CreateContext();

        return (await new ArticleRepository(context).GetInventoryInfoByGuidWithDescendantsAsync(articleGuid, containers)).Active;
    }

    [Fact]
    public async Task ItemsInsideALostContainer_DropOutOfTheArticleTotal_AndComeBackWhenFound()
    {
        var widget = Widget();
        var box = Box();
        await using (var context = postgres.CreateContext())
        {
            context.AddRange(widget, box);
            var loose = Item.CreateItem(widget);
            var inside1 = Item.CreateItem(widget);
            var inside2 = Item.CreateItem(widget);
            inside1.PlaceInsideContainer(box);

            inside2.PlaceInsideContainer(box);

            context.AddRange(loose, inside1, inside2);

            await context.SaveChangesAsync();
        }

        Assert.Equal(3, await ArticleActiveAsync(widget.Guid));

        await MarkLostAsync(box);

        // The two items keep their active status but count as lost because their container is lost.
        Assert.Equal(1, await ArticleActiveAsync(widget.Guid));

        await MarkFoundAsync(box);

        Assert.Equal(3, await ArticleActiveAsync(widget.Guid));
    }

    [Fact]
    public async Task CountingAContainerTree_StopsAtALostSubContainer()
    {
        var widget = Widget();
        var outer = Box();
        var inner = Box();
        await using (var context = postgres.CreateContext())
        {
            context.AddRange(widget, outer, inner);

            inner.PlaceInsideContainer(outer);
            var directlyInOuter = Item.CreateItem(widget);
            var insideInner1 = Item.CreateItem(widget);
            var insideInner2 = Item.CreateItem(widget);
            directlyInOuter.PlaceInsideContainer(outer);

            insideInner1.PlaceInsideContainer(inner);

            insideInner2.PlaceInsideContainer(inner);

            context.AddRange(directlyInOuter, insideInner1, insideInner2);

            await context.SaveChangesAsync();
        }

        Assert.Equal(3, await ArticleActiveInTreeAsync(widget.Guid, outer.Guid));

        await MarkLostAsync(inner);

        // Only the item directly in the active outer box is left; the lost inner box and its contents drop out.
        Assert.Equal(1, await ArticleActiveInTreeAsync(widget.Guid, outer.Guid));

        // Querying the lost inner box directly counts its contents as active, because it is the scope.
        Assert.Equal(2, await ArticleActiveInTreeAsync(widget.Guid, inner.Guid));
    }

    [Fact]
    public async Task AnItemPlacedIntoALostContainer_CountsAsLost()
    {
        var widget = Widget();
        var box = Box();
        await SaveAsync(widget, box);

        await MarkLostAsync(box);

        // Placing into a lost container is allowed now; the item then counts as lost.
        await using (var context = postgres.CreateContext())
        {
            var article = await context.Articles.SingleAsync(a => a.Guid == widget.Guid);
            var parent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == box.Guid);
            var placed = Item.CreateItem(article);
            placed.PlaceInsideContainer(parent);

            context.Items.Add(placed);

            await context.SaveChangesAsync();
        }

        Assert.Equal(0, await ArticleActiveAsync(widget.Guid));

        await MarkFoundAsync(box);

        Assert.Equal(1, await ArticleActiveAsync(widget.Guid));
    }

    [Fact]
    public async Task EventStockInsideALostContainer_DropsOutOfTheArticleNet()
    {
        var sand = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        sand.SetMetrics(Mass.FromKilograms(1), null, null, null);
        var box = Box();
        await SaveAsync(sand, box);

        await using (var context = postgres.CreateContext())
        {
            var loadedSand = await context.Articles.SingleAsync(a => a.Guid == sand.Guid);
            var loadedBox = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == box.Guid);
            context.StockEvents.AddRange(StockEvents.Added(loadedSand, loadedBox, Scalar.FromAmount(10), Instant, Actor));

            await context.SaveChangesAsync();
        }

        await using (var read = postgres.CreateContext())
        {
            Assert.Equal(10, (await new ArticleRepository(read).GetEventInventoryInfoByGuidAsync(sand.Guid)).Active);
        }

        await MarkLostAsync(box);

        await using (var read = postgres.CreateContext())
        {
            Assert.Equal(0, (await new ArticleRepository(read).GetEventInventoryInfoByGuidAsync(sand.Guid)).Active);
        }
    }

    [Fact]
    public async Task TheListHidesItemsInsideALostContainer_UnlessAStatusIsAsked()
    {
        var box = Box();
        var inside = Thing(1);
        await SaveAsync(box);

        await AddToAsync(box, inside);

        await MarkLostAsync(box);

        await using var context = postgres.CreateContext();
        var repository = new ItemRepository(context);

        var defaultList = await repository.GetManyInfoOrderedByGuidAsync(new Pagination());
        var active = await repository.GetManyInfoOrderedByGuidAsync(new Pagination(), status: ItemStatus.Active);

        // The item is active on its own, but its container is lost, so the default listing hides it.
        Assert.DoesNotContain(defaultList.Items, i => i.Guid == inside.Guid);

        // Asking for active items explicitly turns off the hiding. The list does not flag it as inside a lost container:
        // that flag comes from the get-by-guid query (see ItemInfo_FlagsAnItemInsideALostContainer).
        var dto = Assert.Single(active.Items, i => i.Guid == inside.Guid);
        Assert.Equal(ItemStatus.Active, dto.Status);
    }

    [Fact]
    public async Task ItemInfo_FlagsAnItemInsideALostContainer()
    {
        var box = Box();
        var inside = Thing(1);
        await SaveAsync(box);

        await AddToAsync(box, inside);

        await using (var read = postgres.CreateContext())
        {
            var before = await new ItemRepository(read).GetInfoByGuidAsync(inside.Guid);
            Assert.False(before!.InsideLostContainer);
        }

        await MarkLostAsync(box);

        await using var context = postgres.CreateContext();
        var after = await new ItemRepository(context).GetInfoByGuidAsync(inside.Guid);

        Assert.False(after!.Status == ItemStatus.Lost);
        Assert.True(after.InsideLostContainer);
    }
}
