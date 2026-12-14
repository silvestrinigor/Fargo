using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// Item events and stock events are saved together with the item change, so the foreign keys and the cascading delete
/// are checked against PostgreSQL.
/// </summary>
public class StockEventPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

    private static async Task<List<ItemEvent>> ItemEventsOfAsync(FargoDbContext context, Guid itemGuid)
        => await context.ItemEvents
            .AsNoTracking()
            .Where(e => e.ItemGuid == itemGuid)
            .OrderBy(e => e.OccurredAt)
            .ToListAsync();

    private static async Task<List<StockEvent>> StockEventsOfAsync(FargoDbContext context, Guid containerGuid)
        => await context.StockEvents
            .AsNoTracking()
            .Where(e => e.ContainerGuid == containerGuid)
            .OrderBy(e => e.OccurredAt)
            .ToListAsync();

    private static (Article Widget, Article Box) NewArticles(FargoDbContext context)
    {
        var widget = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"));
        var box = Article.NewArticleContainer(new Name($"Box {Guid.NewGuid()}"));

        context.Articles.AddRange(widget, box);

        return (widget, box);
    }

    [Fact]
    public async Task SaveChanges_ShouldRecordTheItemEventsAndTheContainerStockEventsOfAnEntityItem()
    {
        await using var context = postgres.CreateContext();
        var (widget, box) = NewArticles(context);
        var first = Item.CreateItem(box);
        var second = Item.CreateItem(box);
        var item = Item.CreateItem(widget);
        item.PlaceInsideContainer(first);

        context.Items.AddRange(first, second, item);

        context.ItemEvents.Add(ItemEvent.NewCreatedEvent(item, Instant, Actor));
        context.StockEvents.Add(StockEvent.NewItemStockAddedEvent(item, first.Guid, Guid.NewGuid(), Instant, Actor));

        await context.SaveChangesAsync();

        var previousParentGuid = item.ParentItemContainerGuid;
        item.PlaceInsideContainer(second);

        var correlationGuid = Guid.NewGuid();
        var (origin, destination) = StockEvent.NewItemStockMovedEvents(item, first.Guid, second.Guid, correlationGuid, Instant.AddMinutes(1), Actor);

        context.ItemEvents.Add(ItemEvent.NewMovedEvent(item, previousParentGuid, Instant.AddMinutes(1), Actor, correlationGuid));
        context.StockEvents.AddRange(origin, destination);

        await context.SaveChangesAsync();

        var itemEvents = await ItemEventsOfAsync(context, item.Guid);

        Assert.Equal([ItemEventType.Created, ItemEventType.Moved], itemEvents.Select(e => e.ItemEventType));
        Assert.Equal(first.Guid, itemEvents[1].FromItemContainerGuid);
        Assert.Equal(second.Guid, itemEvents[1].ToItemContainerGuid);

        var firstEvents = await StockEventsOfAsync(context, first.Guid);

        Assert.Equal([StockEventType.StockAdded, StockEventType.StockMovedTo], firstEvents.Select(e => e.StockEventType));
        Assert.All(firstEvents, e => Assert.Equal(widget.Guid, e.ArticleGuid));

        var secondEvent = Assert.Single(await StockEventsOfAsync(context, second.Guid));

        Assert.Equal(StockEventType.StockMovedFrom, secondEvent.StockEventType);
        Assert.Equal(StockEffect.Increase, secondEvent.StockEffect);
        Assert.Equal(correlationGuid, secondEvent.CorrelationGuid);
    }

    [Fact]
    public async Task DeletingAContainer_ShouldDeleteItsStockEvents()
    {
        await using var context = postgres.CreateContext();
        var (widget, box) = NewArticles(context);
        var sand = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var kept = Item.CreateItem(box);
        var doomed = Item.CreateItem(box);
        var item = Item.CreateItem(widget);
        item.PlaceInsideContainer(doomed);
        context.Articles.Add(sand);
        context.Items.AddRange(kept, doomed, item);

        var sandEvent = StockEvent.NewStockAddedEvent(sand, doomed, UnitsNet.Scalar.FromAmount(10), Instant, Actor);
        var itemStockEvent = StockEvent.NewItemStockAddedEvent(item, doomed.Guid, Guid.NewGuid(), Instant, Actor);
        var keptEvent = StockEvent.NewStockAddedEvent(sand, kept, UnitsNet.Scalar.FromAmount(3), Instant, Actor);
        context.StockEvents.AddRange(sandEvent, itemStockEvent, keptEvent);

        await context.SaveChangesAsync();

        context.ChangeTracker.Clear();

        context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == doomed.Guid));

        await context.SaveChangesAsync();

        Assert.False(await context.StockEvents.AnyAsync(e => e.Guid == sandEvent.Guid || e.Guid == itemStockEvent.Guid));
        Assert.True(await context.StockEvents.AnyAsync(e => e.Guid == keptEvent.Guid));

        var baseRows = await context.Database
            .SqlQuery<int>($"SELECT count(*)::integer AS \"Value\" FROM events WHERE guid = {sandEvent.Guid} OR guid = {itemStockEvent.Guid}")
            .SingleAsync();
        Assert.Equal(0, baseRows);
    }
    [Fact]
    public async Task GetItemMoviments_ShouldListTheCreationInsideAContainerAndEveryMovement()
    {
        await using var context = postgres.CreateContext();
        var (widget, box) = NewArticles(context);
        var first = Item.CreateItem(box);
        var second = Item.CreateItem(box);
        var item = Item.CreateItem(widget);
        item.PlaceInsideContainer(first);

        context.Items.AddRange(first, second, item);

        context.ItemEvents.Add(ItemEvent.NewCreatedEvent(item, Instant, Actor));

        await context.SaveChangesAsync();

        var previousParentGuid = item.ParentItemContainerGuid;
        item.PlaceInsideContainer(second);

        context.ItemEvents.Add(ItemEvent.NewMovedEvent(item, previousParentGuid, Instant.AddMinutes(1), Actor));

        await context.SaveChangesAsync();

        var moviments = await new ItemRepository(context)
            .GetItemMovimentsInfoByGuidOrderedByOccurredAtAsync(item.Guid);

        Assert.NotNull(moviments);
        Assert.Equal(
            [first.Guid, second.Guid],
            moviments.Select(m => m.MovedToItemContainerGuid));
    }

    [Fact]
    public async Task DeletingAnEventTrackedArticle_ShouldDeleteItsEventsIncludingTheBaseRows()
    {
        await using var context = postgres.CreateContext();
        var sand = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var gravel = Article.NewArticle(new Name($"Gravel {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var silo = Item.CreateItem(Article.NewArticleContainer(new Name($"Silo {Guid.NewGuid()}")));
        context.Articles.AddRange(sand, gravel);

        context.Items.Add(silo);
        var sandEvent = StockEvent.NewStockAddedEvent(sand, silo, UnitsNet.Scalar.FromAmount(10), Instant, Actor);
        var gravelEvent = StockEvent.NewStockAddedEvent(gravel, silo, UnitsNet.Scalar.FromAmount(5), Instant, Actor);
        context.StockEvents.AddRange(sandEvent, gravelEvent);

        await context.SaveChangesAsync();

        // A request loads only the article, so the database deletes the events: when tracked, EF would delete their
        // base rows after the trigger already did.
        context.ChangeTracker.Clear();

        context.Articles.Remove(await context.Articles.SingleAsync(a => a.Guid == sand.Guid));

        await context.SaveChangesAsync();

        Assert.False(await context.StockEvents.AnyAsync(e => e.Guid == sandEvent.Guid));
        Assert.True(await context.StockEvents.AnyAsync(e => e.Guid == gravelEvent.Guid));

        // The base table row goes with it; nothing is left behind without event data.
        var baseRows = await context.Database
            .SqlQuery<int>($"SELECT count(*)::integer AS \"Value\" FROM events WHERE guid = {sandEvent.Guid}")
            .SingleAsync();
        Assert.Equal(0, baseRows);
    }

    [Fact]
    public async Task AnEvent_ShouldKeepItsActorEvenWhenNoActorWithThatGuidExists()
    {
        await using var context = postgres.CreateContext();
        var sand = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var silo = Item.CreateItem(Article.NewArticleContainer(new Name($"Silo {Guid.NewGuid()}")));
        context.Articles.Add(sand);

        context.Items.Add(silo);
        var stockEvent = StockEvent.NewStockAddedEvent(sand, silo, UnitsNet.Scalar.FromAmount(1), Instant, Actor);
        context.StockEvents.Add(stockEvent);

        await context.SaveChangesAsync();

        var stored = await context.StockEvents.AsNoTracking().SingleAsync(e => e.Guid == stockEvent.Guid);

        Assert.Equal(Actor, stored.ActorGuid);
    }
}
