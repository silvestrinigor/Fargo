using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Persistence.Repositories;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The lost figures next to the active ones: stock, mass and volume, for entity-tracked and event-tracked articles. A
/// container's lost status only matters below the container a query starts from.
/// </summary>
public class LostFiguresPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

    private static Item Box() => Item.CreateItem(Article.NewArticleContainer(new Name($"Box {Guid.NewGuid()}")));

    private static Article Widget(ArticleTrackingMode mode = ArticleTrackingMode.Entity, double kilograms = 2)
    {
        var article = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"), mode);
        article.SetMetrics(Mass.FromKilograms(kilograms), Length.FromMillimeters(10), Length.FromMillimeters(10), Length.FromMillimeters(10));

        return article;
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = postgres.CreateContext();

        context.AddRange(entities);

        await context.SaveChangesAsync();
    }

    private async Task PlaceAsync(Item container, Article article, int count)
    {
        await using var context = postgres.CreateContext();

        var parent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == container.Guid);
        var loadedArticle = await context.Articles.SingleAsync(a => a.Guid == article.Guid);

        for (var i = 0; i < count; i++)
        {
            var item = Item.CreateItem(loadedArticle);
            item.PlaceInsideContainer(parent);

            context.Items.Add(item);
        }

        await context.SaveChangesAsync();
    }

    // A box inside another one is an item of the outer box.
    private async Task NestAsync(Item outer, Item inner)
    {
        await using var context = postgres.CreateContext();

        var parent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == outer.Guid);
        var child = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == inner.Guid);

        child.PlaceInsideContainer(parent);

        await context.SaveChangesAsync();
    }

    private async Task SetLostAsync(Item item, bool lost)
    {
        await using var context = postgres.CreateContext();

        var loaded = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == item.Guid);

        if (lost)
        {
            loaded.MarkLost();
        }
        else
        {
            loaded.MarkFound();
        }

        await context.SaveChangesAsync();
    }

    private async Task LoseOneAsync(Article article, Item container)
    {
        await using var context = postgres.CreateContext();

        var item = await context.Items.Include(i => i.Article)
            .FirstAsync(i => i.ArticleGuid == article.Guid && i.ParentItemContainerGuid == container.Guid && i.Status == ItemStatus.Active);

        item.MarkLost();

        await context.SaveChangesAsync();
    }

    private async Task AddEventAsync(Article article, Item container, ArticleItemEventType type, double quantity)
    {
        await using var context = postgres.CreateContext();

        var loadedArticle = await context.Articles.SingleAsync(a => a.Guid == article.Guid);
        var loadedBox = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == container.Guid);

        context.ArticleItemEvents.Add(type switch
        {
            ArticleItemEventType.Added => ArticleItemEvent.NewAddedEvent(loadedArticle, loadedBox, Scalar.FromAmount(quantity), Instant, Actor),
            ArticleItemEventType.Lost => ArticleItemEvent.NewLostEvent(loadedArticle, loadedBox, Scalar.FromAmount(quantity), Instant, Actor),
            ArticleItemEventType.Found => ArticleItemEvent.NewFoundEvent(loadedArticle, loadedBox, Scalar.FromAmount(quantity), Instant, Actor),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        });

        await context.SaveChangesAsync();
    }

    private async Task<DateTimeOffset> DatabaseNowAsync()
    {
        await using var context = postgres.CreateContext();

        return await context.Database.SqlQuery<DateTimeOffset>($"SELECT clock_timestamp() AS \"Value\"").SingleAsync();
    }

    private async Task<(double Active, double Lost)> InventoryAsync(Article article, params Guid[] scope)
    {
        await using var context = postgres.CreateContext();

        var repository = new ArticleRepository(context);

        var inventory = article.TrackingMode == ArticleTrackingMode.Event
            ? await repository.GetEventInventoryInfoByGuidAsync(article.Guid, scope.Length == 0 ? null : scope)
            : scope.Length == 0
                ? await repository.GetInventoryInfoByGuidAsync(article.Guid)
                : await repository.GetInventoryInfoByGuidWithDescendantsAsync(article.Guid, scope);

        return (inventory.Active, inventory.Lost);
    }

    [Fact]
    public async Task ALostItem_IsLostAndNotActive_InTheWholeSystemAndInItsContainer()
    {
        var widget = Widget();
        var box = Box();
        await SaveAsync(widget, box);

        await PlaceAsync(box, widget, 3);

        Assert.Equal((3d, 0d), await InventoryAsync(widget));

        await LoseOneAsync(widget, box);

        Assert.Equal((2d, 1d), await InventoryAsync(widget));
        Assert.Equal((2d, 1d), await InventoryAsync(widget, box.Guid));
    }

    [Fact]
    public async Task ItemsInsideALostContainer_AreLostAboveIt_AndActiveWhenTheQueryStartsAtIt()
    {
        var widget = Widget();
        var shelf = Box();
        var inner = Box();
        await SaveAsync(widget, shelf, inner);

        await NestAsync(shelf, inner);

        await PlaceAsync(shelf, widget, 1);

        await PlaceAsync(inner, widget, 2);

        await SetLostAsync(inner, true);

        Assert.Equal((1d, 2d), await InventoryAsync(widget, shelf.Guid));
        Assert.Equal((2d, 0d), await InventoryAsync(widget, inner.Guid));
        Assert.Equal((1d, 2d), await InventoryAsync(widget));

        await SetLostAsync(inner, false);

        Assert.Equal((3d, 0d), await InventoryAsync(widget, shelf.Guid));
    }

    [Fact]
    public async Task AnItemLostOnItsOwnInsideALostContainer_IsCountedOnceAsLost()
    {
        var widget = Widget();
        var shelf = Box();
        var inner = Box();
        await SaveAsync(widget, shelf, inner);

        await NestAsync(shelf, inner);

        await PlaceAsync(inner, widget, 2);

        await LoseOneAsync(widget, inner);

        await SetLostAsync(inner, true);

        Assert.Equal((0d, 2d), await InventoryAsync(widget, shelf.Guid));

        await SetLostAsync(inner, false);

        Assert.Equal((1d, 1d), await InventoryAsync(widget, shelf.Guid));
    }

    [Fact]
    public async Task TheInventoryAtAnInstant_ReportsTheLostFigureWithTheStatusOfThatInstant()
    {
        var widget = Widget();
        var box = Box();
        await SaveAsync(widget, box);

        await PlaceAsync(box, widget, 2);

        await Task.Delay(100);
        var beforeLoss = await DatabaseNowAsync();
        await Task.Delay(100);

        await LoseOneAsync(widget, box);

        await Task.Delay(100);
        var afterLoss = await DatabaseNowAsync();

        await using var context = postgres.CreateContext();
        var repository = new ArticleRepository(context);

        var before = await repository.GetInventoryInfoByGuidAtInstantAsync(widget.Guid, beforeLoss, [box.Guid]);
        var after = await repository.GetInventoryInfoByGuidAtInstantAsync(widget.Guid, afterLoss, [box.Guid]);
        var wholeAfter = await repository.GetInventoryInfoByGuidAtInstantAsync(widget.Guid, afterLoss);

        Assert.Equal((2d, 0d), (before.Active, before.Lost));
        Assert.Equal((1d, 1d), (after.Active, after.Lost));
        Assert.Equal((1d, 1d), (wholeAfter.Active, wholeAfter.Lost));
    }

    [Fact]
    public async Task EventTrackedStock_LostBalanceAndLostContainers_AreTheLostFigure()
    {
        var sand = Widget(ArticleTrackingMode.Event, 1);
        var shelf = Box();
        var inner = Box();
        await SaveAsync(sand, shelf, inner);

        await NestAsync(shelf, inner);

        await AddEventAsync(sand, shelf, ArticleItemEventType.Added, 10);

        await AddEventAsync(sand, shelf, ArticleItemEventType.Lost, 3);

        await AddEventAsync(sand, shelf, ArticleItemEventType.Found, 1);

        Assert.Equal((8d, 2d), await InventoryAsync(sand, shelf.Guid));

        await AddEventAsync(sand, inner, ArticleItemEventType.Added, 5);

        await SetLostAsync(inner, true);

        Assert.Equal((8d, 7d), await InventoryAsync(sand, shelf.Guid));
        Assert.Equal((5d, 0d), await InventoryAsync(sand, inner.Guid));
        Assert.Equal((8d, 7d), await InventoryAsync(sand));

        await SetLostAsync(inner, false);

        Assert.Equal((13d, 2d), await InventoryAsync(sand, shelf.Guid));
    }

    [Fact]
    public async Task TheContainerMassAndVolume_SplitIntoActiveAndLost()
    {
        var widget = Widget(kilograms: 2);
        var sand = Widget(ArticleTrackingMode.Event, 1);
        var shelf = Box();
        var inner = Box();
        await SaveAsync(widget, sand, shelf, inner);

        await NestAsync(shelf, inner);

        await PlaceAsync(shelf, widget, 3);

        await PlaceAsync(inner, widget, 2);

        await AddEventAsync(sand, shelf, ArticleItemEventType.Added, 10);

        await LoseOneAsync(widget, shelf);

        await AddEventAsync(sand, shelf, ArticleItemEventType.Lost, 4);

        // Direct to the shelf: 2 active widgets (4 kg) and 6 sand (6 kg); 1 lost widget (2 kg) and 4 lost sand (4 kg).
        // Inside the inner box: 2 widgets, 4 kg.
        await using (var read = postgres.CreateContext())
        {
            var contents = await new ItemRepository(read).GetContainerContentsAsync(shelf.Guid);

            Assert.Equal(14, contents!.Mass.Total.Kilograms, 6);
            Assert.Equal(6, contents.LostMass.Kilograms, 6);
            Assert.Equal(1000d * (2 + 6), contents.DirectVolume.Total.CubicMillimeters, 3);
            Assert.Equal(1000d * (1 + 4), contents.LostVolume.CubicMillimeters, 3);
        }

        await SetLostAsync(inner, true);

        // The lost box drops out of the active figures, and its 4 kg counts as lost, which makes 10 kg.
        await using (var read = postgres.CreateContext())
        {
            var contents = await new ItemRepository(read).GetContainerContentsAsync(shelf.Guid);

            Assert.Equal(10, contents!.Mass.Total.Kilograms, 6);
            Assert.Equal(10, contents.LostMass.Kilograms, 6);
        }

        // The lost box queried on its own shows its contents as active.
        await using (var read = postgres.CreateContext())
        {
            var contents = await new ItemRepository(read).GetContainerContentsAsync(inner.Guid);

            Assert.Equal(4, contents!.Mass.Total.Kilograms, 6);
            Assert.Equal(0, contents.LostMass.Kilograms, 6);
        }
    }
}
