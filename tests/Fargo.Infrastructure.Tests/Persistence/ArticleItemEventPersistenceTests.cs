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
/// Item events are saved together with the item change, so the foreign keys and the cascading delete
/// are checked against PostgreSQL.
/// </summary>
public class ArticleItemEventPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

    private static async Task<List<ArticleItemEvent>> EventsOfAsync(FargoDbContext context, Guid itemGuid)
        => await context.ArticleItemEvents
            .AsNoTracking()
            .Where(e => e.ItemGuid == itemGuid)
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
    public async Task SaveChanges_ShouldKeepTheEventsOfAnItemThroughCreationMovesAndDeletion()
    {
        await using var context = postgres.CreateContext();
        var (widget, box) = NewArticles(context);
        var first = Item.CreateItem(box);
        var second = Item.CreateItem(box);
        var item = Item.CreateItem(widget);
        item.PlaceInsideContainer(first);

        context.Items.AddRange(first, second, item);

        context.ArticleItemEvents.Add(ArticleItemEvent.NewItemCreatedEvent(item, Instant, Actor));

        await context.SaveChangesAsync();

        var previousParentGuid = item.ParentItemContainerGuid;
        item.PlaceInsideContainer(second);

        context.ArticleItemEvents.Add(ArticleItemEvent.NewItemMovedEvent(item, previousParentGuid, Instant, Actor));

        await context.SaveChangesAsync();

        context.ArticleItemEvents.Add(ArticleItemEvent.NewItemDeletedEvent(item, Instant, Actor));

        context.Items.Remove(item);

        await context.SaveChangesAsync();

        Assert.False(await context.Items.AnyAsync(i => i.Guid == item.Guid));

        var events = await EventsOfAsync(context, item.Guid);

        Assert.Equal(
            [ArticleItemEventType.Added, ArticleItemEventType.Moved, ArticleItemEventType.Removed],
            events.Select(e => e.ArticleItemEventType));
        Assert.Equal(first.Guid, events[0].ToItemContainerGuid);
        Assert.Equal(first.Guid, events[1].FromItemContainerGuid);
        Assert.Equal(second.Guid, events[1].ToItemContainerGuid);
        Assert.Equal(second.Guid, events[2].FromItemContainerGuid);
        Assert.All(events, e => Assert.Equal(widget.Guid, e.ArticleGuid));
    }

    [Fact]
    public async Task SaveChanges_WhenAContainerIsDeletedWithItsItems_ShouldKeepTheirDeletionEvents()
    {
        await using var context = postgres.CreateContext();
        var (widget, box) = NewArticles(context);
        var outer = Item.CreateItem(box);
        var inner = Item.CreateItem(box);
        inner.PlaceInsideContainer(outer);
        var item = Item.CreateItem(widget);
        item.PlaceInsideContainer(inner);

        context.Items.AddRange(outer, inner, item);

        await context.SaveChangesAsync();

        var repository = new ItemRepository(context);
        var contained = await repository.GetContainedItemsAsync(outer.Guid);

        Assert.Equivalent(
            new[] { new ContainedItem(inner.Guid, box.Guid, outer.Guid, ItemStatus.Active), new ContainedItem(item.Guid, widget.Guid, inner.Guid, ItemStatus.Active) },
            contained);

        // Only the root is tracked: the items inside it go away through the database cascade.
        context.ChangeTracker.Clear();
        var trackedOuter = await repository.GetByGuidAsync(outer.Guid);

        foreach (var containedItem in contained)
        {
            context.ArticleItemEvents.Add(ArticleItemEvent.NewContainedItemDeletedEvent(containedItem.ItemGuid, containedItem.ArticleGuid, containedItem.ParentItemGuid, Instant, Actor));
        }

        context.ArticleItemEvents.Add(ArticleItemEvent.NewItemDeletedEvent(trackedOuter!, Instant, Actor));

        context.Items.Remove(trackedOuter!);

        await context.SaveChangesAsync();

        Assert.False(await context.Items.AnyAsync(i => i.Guid == item.Guid));

        foreach (var deleted in new[] { outer, inner, item })
        {
            var deletion = Assert.Single(await EventsOfAsync(context, deleted.Guid));

            Assert.Equal(ArticleItemEventType.Removed, deletion.ArticleItemEventType);
            Assert.Null(deletion.ToItemContainerGuid);
        }

        // Each deletion names the parent the item had. The deleted container had none.
        Assert.Null((await EventsOfAsync(context, outer.Guid)).Single().FromItemContainerGuid);
        Assert.Equal(outer.Guid, (await EventsOfAsync(context, inner.Guid)).Single().FromItemContainerGuid);
        Assert.Equal(inner.Guid, (await EventsOfAsync(context, item.Guid)).Single().FromItemContainerGuid);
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
        var sandEvent = ArticleItemEvent.NewAddedEvent(sand, silo, UnitsNet.Scalar.FromAmount(10), Instant, Actor);
        var gravelEvent = ArticleItemEvent.NewAddedEvent(gravel, silo, UnitsNet.Scalar.FromAmount(5), Instant, Actor);
        context.ArticleItemEvents.AddRange(sandEvent, gravelEvent);

        await context.SaveChangesAsync();

        // A request loads only the article, so the database deletes the events: when tracked, EF would delete their
        // base rows after the trigger already did.
        context.ChangeTracker.Clear();

        context.Articles.Remove(await context.Articles.SingleAsync(a => a.Guid == sand.Guid));

        await context.SaveChangesAsync();

        Assert.False(await context.ArticleItemEvents.AnyAsync(e => e.Guid == sandEvent.Guid));
        Assert.True(await context.ArticleItemEvents.AnyAsync(e => e.Guid == gravelEvent.Guid));

        // The base table row goes with it; nothing is left behind without event data.
        var baseRows = await context.Database
            .SqlQuery<int>($"SELECT count(*)::integer AS \"Value\" FROM events WHERE guid = {sandEvent.Guid}")
            .SingleAsync();
        Assert.Equal(0, baseRows);
    }

    [Fact]
    public async Task TheEventsOfADeletedItem_ShouldStayWhenOnlyTheItemIsDeleted()
    {
        await using var context = postgres.CreateContext();
        var widget = Article.NewArticle(new Name($"Widget {Guid.NewGuid()}"));
        var item = Item.CreateItem(widget);
        context.Items.Add(item);

        context.ArticleItemEvents.Add(ArticleItemEvent.NewItemCreatedEvent(item, Instant, Actor));

        await context.SaveChangesAsync();

        context.Items.Remove(item);

        await context.SaveChangesAsync();

        Assert.Equal(1, await context.ArticleItemEvents.CountAsync(e => e.ItemGuid == item.Guid));
    }

    [Fact]
    public async Task AnEvent_ShouldKeepItsActorEvenWhenNoActorWithThatGuidExists()
    {
        await using var context = postgres.CreateContext();
        var sand = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var silo = Item.CreateItem(Article.NewArticleContainer(new Name($"Silo {Guid.NewGuid()}")));
        context.Articles.Add(sand);

        context.Items.Add(silo);
        var itemEvent = ArticleItemEvent.NewAddedEvent(sand, silo, UnitsNet.Scalar.FromAmount(1), Instant, Actor);
        context.ArticleItemEvents.Add(itemEvent);

        await context.SaveChangesAsync();

        var stored = await context.ArticleItemEvents.AsNoTracking().SingleAsync(e => e.Guid == itemEvent.Guid);

        Assert.Equal(Actor, stored.ActorGuid);
    }
}
