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
/// A lost item is taken out of its container, so every query that reads containers is right without knowing about the
/// status. The checks run against PostgreSQL because that is where those queries live.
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
        var from = loaded.ParentItemContainerGuid;

        loaded.MarkLost();
        var now = DateTimeOffset.UtcNow;
        context.ArticleItemEvents.Add(ArticleItemEvent.NewItemLostEvent(loaded, from, now, Actor));
        context.ItemEvents.Add(ItemEvent.NewLostEvent(loaded, from, now, Actor));

        await context.SaveChangesAsync();
    }

    private async Task MarkFoundAsync(Item item, Guid? destinationGuid)
    {
        await using var context = postgres.CreateContext();

        var loaded = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == item.Guid);
        var destination = destinationGuid is { } guid
            ? await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == guid)
            : null;

        loaded.MarkFound(destination);
        var now = DateTimeOffset.UtcNow;
        context.ArticleItemEvents.Add(ArticleItemEvent.NewItemFoundEvent(loaded, now, Actor));
        context.ItemEvents.Add(ItemEvent.NewFoundEvent(loaded, now, Actor));

        await context.SaveChangesAsync();
    }

    private async Task<double> InventoryAsync(Item container, Item item)
    {
        await using var context = postgres.CreateContext();

        var repository = new ItemRepository(context);

        // The container and the containers nested in it.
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
    public async Task ALostItem_IsSavedOutOfItsContainer_WithItsStatusAndTheContainerItCameFrom()
    {
        var box = Box();
        var tool = Thing(1);
        await SaveAsync(box);
        await AddToAsync(box, tool);

        await MarkLostAsync(tool);

        await using var context = postgres.CreateContext();
        var saved = await context.Items.AsNoTracking().SingleAsync(i => i.Guid == tool.Guid);

        Assert.Equal(ItemStatus.Lost, saved.Status);
        Assert.Null(saved.ParentItemContainerGuid);
        Assert.Equal(box.Guid, saved.LostFromContainerGuid);

        var lost = await context.ArticleItemEvents.AsNoTracking().SingleAsync(e => e.ItemGuid == tool.Guid && e.ArticleItemEventType == ArticleItemEventType.Lost);
        Assert.Equal(box.Guid, lost.FromItemContainerGuid);
        Assert.Null(lost.ToItemContainerGuid);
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

        await MarkFoundAsync(tool, box.Guid);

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

        await MarkFoundAsync(tool, box.Guid);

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
    public async Task WhatIsInsideALostContainer_StaysInsideIt_AndLeavesTheInventoryOfWhatHeldIt()
    {
        var shelf = Box();
        var crate = Box();
        var tool = Thing(2);
        crate.PlaceInsideContainer(shelf);
        await SaveAsync(shelf, crate);
        await AddToAsync(crate, tool);

        Assert.Equal(1, await InventoryAsync(shelf, tool));

        await MarkLostAsync(crate);

        // The tool never moved, and it is no longer in what the shelf holds.
        Assert.Equal(0, await InventoryAsync(shelf, tool));
        Assert.Equal(1, await InventoryAsync(crate, tool));
        Assert.Equal(0, await MassAsync(shelf), 6);
        Assert.Equal(2, await MassAsync(crate), 6);

        await using var context = postgres.CreateContext();
        Assert.Equal(crate.Guid, (await context.Items.AsNoTracking().SingleAsync(i => i.Guid == tool.Guid)).ParentItemContainerGuid);
    }

    [Fact]
    public async Task TheListFiltersByStatus_AndShowsWhereALostItemWas()
    {
        var box = Box();
        var tool = Thing(1);
        var other = Thing(1);
        await SaveAsync(box);
        await AddToAsync(box, tool, other);
        await MarkLostAsync(tool);

        await using var context = postgres.CreateContext();
        var repository = new ItemRepository(context);

        var lost = await repository.GetManyInfoOrderedByGuidAsync(new Pagination(), status: ItemStatus.Lost);
        var active = await repository.GetManyInfoOrderedByGuidAsync(new Pagination(), status: ItemStatus.Active);

        var dto = Assert.Single(lost.Items, i => i.Guid == tool.Guid);
        Assert.Equal(ItemStatus.Lost, dto.Status);
        Assert.Equal(box.Guid, dto.LostFromContainerGuid);
        Assert.DoesNotContain(active.Items, i => i.Guid == tool.Guid);
        Assert.Contains(active.Items, i => i.Guid == other.Guid && i.Status == ItemStatus.Active);

        var moviments = await repository.GetItemMovimentsInfoByGuidOrderedByOccurredAtAsync(tool.Guid);
        // Only the loss is recorded here: the item was placed without an event.
        var loss = Assert.Single(moviments!);
        Assert.Null(loss.MovedToItemContainerGuid);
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

            context.ArticleItemEvents.AddRange(
                ArticleItemEvent.NewAddedEvent(loadedSand, loadedBox, Scalar.FromAmount(10), Instant, Actor),
                ArticleItemEvent.NewLostEvent(loadedSand, loadedBox, Scalar.FromAmount(4), Instant.AddMinutes(1), Actor),
                ArticleItemEvent.NewFoundEvent(loadedSand, loadedBox, Scalar.FromAmount(1), Instant.AddMinutes(2), Actor));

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
        await MarkFoundAsync(tool, box.Guid);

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

        Assert.Equal(["Active", "Lost"], names);

        var item = Thing(1);
        await SaveAsync(item);

        await using var check = postgres.CreateContext();
        Assert.Equal(ItemStatus.Active, (await check.Items.AsNoTracking().SingleAsync(i => i.Guid == item.Guid)).Status);
    }
}
