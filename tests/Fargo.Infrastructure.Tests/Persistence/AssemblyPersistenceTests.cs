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
using UnitsNet.NumberExtensions.NumberToScalar;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The queries and database behaviour assembly relies on: the net stock in one container, the pick of the items to
/// consume, and what happens to the consumed components when their kit item is deleted or disassembled. They run against
/// PostgreSQL because the queries are SQL and the cascade is a foreign key.
/// </summary>
public class AssemblyPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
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

    private static Article NewArticle(ArticleTrackingMode mode = ArticleTrackingMode.Entity)
        => Article.NewArticle(new Name($"Article {Guid.NewGuid()}"), mode);

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = postgres.CreateContext();

        context.AddRange(entities);

        await context.SaveChangesAsync();
    }

    private async Task<Item> PlacedAsync(Article article, Item container, DateTimeOffset? producedAt = null)
    {
        await using var context = postgres.CreateContext();

        var parent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == container.Guid);

        var loadedArticle = await context.Articles.SingleAsync(a => a.Guid == article.Guid);

        var item = Item.CreateItem(loadedArticle, producedAt);
        item.PlaceInsideContainer(parent);

        context.Items.Add(item);

        await context.SaveChangesAsync();

        return item;
    }

    [Fact]
    public async Task GetEventNetQuantityAsync_ShouldCountEventsByTheirDirection()
    {
        var article = NewArticle(ArticleTrackingMode.Event);
        var shelf = Box();
        var dock = Box();
        await SaveAsync(article, shelf, dock);

        var now = DateTimeOffset.UtcNow;
        var operation = Guid.NewGuid();

        await using (var context = postgres.CreateContext())
        {
            var loadedShelf = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == shelf.Guid);
            var loadedDock = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == dock.Guid);
            var loadedArticle = await context.Articles.SingleAsync(a => a.Guid == article.Guid);

            context.ArticleItemEvents.AddRange(
                ArticleItemEvent.NewAddedEvent(loadedArticle, loadedShelf, 10.Amount(), now, Actor),
                ArticleItemEvent.NewConsumedEvent(loadedArticle, loadedShelf, 4.Amount(), operation, now, Actor),
                ArticleItemEvent.NewProducedEvent(loadedArticle, loadedShelf, 1.5.Amount(), operation, now, Actor),
                ArticleItemEvent.NewAddedEvent(loadedArticle, loadedDock, 99.Amount(), now, Actor));

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        Assert.Equal(7.5, await new ItemRepository(read).GetEventNetQuantityAsync(article.Guid, shelf.Guid));
        Assert.Equal(0, await new ItemRepository(read).GetEventNetQuantityAsync(article.Guid, Guid.NewGuid()));
    }

    [Fact]
    public async Task GetAssemblableItemsAsync_ShouldTakeActiveUnfixedItemsSoonestExpiringFirst()
    {
        var article = NewArticle();
        article.ShelfLife = TimeSpan.FromDays(10);
        var shelf = Box();
        await SaveAsync(article, shelf);

        var now = DateTimeOffset.UtcNow;
        var late = await PlacedAsync(article, shelf, now);
        var early = await PlacedAsync(article, shelf, now.AddDays(-5));
        var never = await PlacedAsync(NewArticleSameAs(article), shelf);
        var lost = await PlacedAsync(article, shelf, now.AddDays(-9));

        await using (var context = postgres.CreateContext())
        {
            (await context.Items.SingleAsync(i => i.Guid == lost.Guid)).MarkLost();

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var taken = await new ItemRepository(read).GetAssemblableItemsAsync(article.Guid, shelf.Guid, 5);

        Assert.Equal([early.Guid, late.Guid], taken.Select(i => i.Guid));
        Assert.DoesNotContain(never.Guid, taken.Select(i => i.Guid));
    }

    // A second item of another article never shows up for the first article.
    private Article NewArticleSameAs(Article _) => NewArticleSaved();

    private Article NewArticleSaved()
    {
        var other = NewArticle();

        using var context = postgres.CreateContext();
        context.Articles.Add(other);
        context.SaveChanges();

        return other;
    }

    [Fact]
    public async Task DeletingAKitItem_ShouldDeleteItsConsumedComponents()
    {
        var screw = NewArticle();
        var kit = NewArticle();
        var shelf = Box();
        await SaveAsync(screw, kit, shelf);
        var component = await PlacedAsync(screw, shelf);
        var kitItem = await PlacedAsync(kit, shelf);

        await using (var context = postgres.CreateContext())
        {
            var loadedKit = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == kitItem.Guid);
            var loadedComponent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == component.Guid);

            loadedComponent.Consume(loadedKit);

            await context.SaveChangesAsync();
        }

        await using (var context = postgres.CreateContext())
        {
            var contained = await new ItemRepository(context).GetContainedItemsAsync(kitItem.Guid);

            Assert.Equal(ItemStatus.Consumed, Assert.Single(contained).Status);

            context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == kitItem.Guid));

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        Assert.False(await read.Items.AnyAsync(i => i.Guid == component.Guid));
    }

    [Fact]
    public async Task RestoringComponentsAndDeletingTheKitItem_ShouldKeepTheComponents()
    {
        var screw = NewArticle();
        var kit = NewArticle();
        var shelf = Box();
        var dock = Box();
        await SaveAsync(screw, kit, shelf, dock);
        var component = await PlacedAsync(screw, shelf);
        var kitItem = await PlacedAsync(kit, shelf);

        await using (var context = postgres.CreateContext())
        {
            var loadedKit = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == kitItem.Guid);
            var loadedComponent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == component.Guid);

            loadedComponent.Consume(loadedKit);

            await context.SaveChangesAsync();
        }

        await using (var context = postgres.CreateContext())
        {
            var repository = new ItemRepository(context);
            var loadedDock = await repository.GetByGuidAsync(dock.Guid);
            var consumed = await repository.GetConsumedComponentsAsync(kitItem.Guid);

            Assert.Equal(component.Guid, Assert.Single(consumed).Guid);

            consumed[0].Restore(loadedDock!);

            repository.Remove((await repository.GetByGuidAsync(kitItem.Guid))!);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var restored = await read.Items.SingleAsync(i => i.Guid == component.Guid);

        Assert.Equal(ItemStatus.Active, restored.Status);
        Assert.Equal(dock.Guid, restored.ParentItemContainerGuid);
        Assert.False(await read.Items.AnyAsync(i => i.Guid == kitItem.Guid));
    }

    [Fact]
    public async Task ConsumingAComponent_ShouldRemoveItFromTheStockOfItsSourceContainer()
    {
        var screw = NewArticle();
        var kit = NewArticle();
        var shelf = Box();
        await SaveAsync(screw, kit, shelf);
        var component = await PlacedAsync(screw, shelf);
        var kitItem = await PlacedAsync(kit, shelf);

        await using (var context = postgres.CreateContext())
        {
            var loadedKit = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == kitItem.Guid);
            var loadedComponent = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == component.Guid);

            loadedComponent.Consume(loadedKit);

            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        var repository = new ItemRepository(read);

        Assert.Empty(await repository.GetAssemblableItemsAsync(screw.Guid, shelf.Guid, 5));
        Assert.Single(await repository.GetAssemblableItemsAsync(kit.Guid, shelf.Guid, 5));
    }

    [Fact]
    public async Task AKitWithSeveralComponents_ShouldBeSavedAndReloadedWithAllOfThem()
    {
        var screw = NewArticle();
        var plate = NewArticle();
        var kit = Article.NewArticleKit(new Name($"Kit {Guid.NewGuid()}"), [(screw, 2.Amount()), (plate, 1.Amount())]);

        await SaveAsync(kit);

        await using var read = postgres.CreateContext();

        var loaded = await new ArticleRepository(read).GetByGuidAsync(kit.Guid);

        Assert.Equal(
            new[] { screw.Guid, plate.Guid }.Order(),
            loaded!.KitComponents.Select(c => c.FromArticleGuid).Order());
    }
    [Fact]
    public async Task AcquireArticleStockInContainerLockAsync_ShouldRunInsideATransaction()
    {
        await using var context = postgres.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();

        await new ItemRepository(context).AcquireArticleStockInContainerLockAsync(Guid.NewGuid(), Guid.NewGuid());

        await transaction.RollbackAsync();
    }
}
