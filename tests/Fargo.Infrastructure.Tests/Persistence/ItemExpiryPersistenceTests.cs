using Fargo.Application.Commands.Items;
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

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The expiry of an item is stored, kept in step with the shelf life of its article by a trigger, and reported by the
/// maintenance service, so it is checked against PostgreSQL.
/// </summary>
public class ItemExpiryPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

    private static Article Milk(TimeSpan? shelfLife)
    {
        var article = Article.NewArticle(new Name($"Milk {Guid.NewGuid()}"));
        article.ShelfLife = shelfLife;

        return article;
    }

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = postgres.CreateContext();

        context.AddRange(entities);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Runs the expiry batch like the maintenance service does, a transaction per batch, until nothing is left.
    /// </summary>
    private async Task ExpireAsync(DateTimeOffset now)
    {
        while (true)
        {
            await using var context = postgres.CreateContext();
            await using var transaction = await context.Database.BeginTransactionAsync();

            var handler = new ItemExpireBatchCommandHandler(
                new ItemRepository(context), new ItemEventRepository(context), new FixedClock(now));

            var count = await handler.HandleAsync(new ItemExpireBatchCommand(100));

            await context.SaveChangesAsync();

            await transaction.CommitAsync();

            if (count == 0)
            {
                return;
            }
        }
    }

    private async Task<List<ArticleItemEvent>> EventsAsync(Item item, ArticleItemEventType type)
    {
        await using var context = postgres.CreateContext();

        return await context.ArticleItemEvents.AsNoTracking()
            .Where(e => e.ItemGuid == item.Guid && e.ArticleItemEventType == type)
            .ToListAsync();
    }

    private async Task<List<ItemEvent>> ExpiredEventsAsync(Item item)
    {
        await using var context = postgres.CreateContext();

        return await context.ItemEvents.AsNoTracking()
            .Where(e => e.ItemGuid == item.Guid && e.ItemEventType == ItemEventType.Expired)
            .ToListAsync();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task TheExpiry_IsStoredWithTheItem_AndTheProductionDateWithItsCreationEvent()
    {
        var article = Milk(TimeSpan.FromDays(10));
        var produced = new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);
        var item = Item.CreateItem(article, produced);
        await SaveAsync(article, item, ArticleItemEvent.NewItemCreatedEvent(item, DateTimeOffset.UtcNow, Actor));

        await using var context = postgres.CreateContext();
        var saved = await context.Items.AsNoTracking().SingleAsync(i => i.Guid == item.Guid);

        Assert.Equal(produced, saved.ProducedAt);
        Assert.Equal(produced.AddDays(10), saved.ExpiresAt);
        Assert.Null(saved.ExpiredNotifiedAt);
        Assert.Equal(produced, (await EventsAsync(item, ArticleItemEventType.Added)).Single().ProducedAt);
    }

    [Fact]
    public async Task OnlyDueItems_ThatWereNotReported_AreTaken_AndEachIsReportedOnce()
    {
        var shortLife = Milk(TimeSpan.FromDays(1));
        var longLife = Milk(TimeSpan.FromDays(365));
        var noLife = Milk(null);
        var now = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var produced = now.AddDays(-5);

        var due = Item.CreateItem(shortLife, produced);
        var notDue = Item.CreateItem(longLife, produced);
        var noShelfLife = Item.CreateItem(noLife, produced);
        var noDate = Item.CreateItem(shortLife);
        var lost = Item.CreateItem(shortLife, produced);
        lost.MarkLost();

        await SaveAsync(shortLife, longLife, noLife, due, notDue, noShelfLife, noDate, lost);

        await ExpireAsync(now);

        await ExpireAsync(now);

        var expired = Assert.Single(await ExpiredEventsAsync(due));
        Assert.Equal(produced.AddDays(1), expired.OccurredAt);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, expired.ActorGuid);

        // A lost item keeps its container and can still expire, so it is reported like any due item.
        Assert.Single(await ExpiredEventsAsync(lost));

        foreach (var other in new[] { notDue, noShelfLife, noDate })
        {
            Assert.Empty(await ExpiredEventsAsync(other));
        }

        await using var context = postgres.CreateContext();
        Assert.Equal(now, (await context.Items.AsNoTracking().SingleAsync(i => i.Guid == due.Guid)).ExpiredNotifiedAt);
    }

    [Fact]
    public async Task TwoInstances_NeverTakeTheSameItem()
    {
        var article = Milk(TimeSpan.FromDays(1));
        var now = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var items = Enumerable.Range(0, 20).Select(_ => Item.CreateItem(article, now.AddDays(-9))).ToArray();
        await SaveAsync([article, .. items]);

        await using var firstContext = postgres.CreateContext();
        await using var secondContext = postgres.CreateContext();
        await using var firstTransaction = await firstContext.Database.BeginTransactionAsync();
        await using var secondTransaction = await secondContext.Database.BeginTransactionAsync();

        var first = await new ItemRepository(firstContext).TakeExpiredAsync(now, 5);
        var second = await new ItemRepository(secondContext).TakeExpiredAsync(now, 5);

        Assert.Equal(5, first.Count);
        Assert.Equal(5, second.Count);
        Assert.Empty(first.Select(i => i.Guid).Intersect(second.Select(i => i.Guid)));
    }

    [Fact]
    public async Task ChangingTheShelfLife_MovesTheExpiryOfItsItems_AndClearsItWhenRemoved()
    {
        var article = Milk(TimeSpan.FromDays(10));
        var produced = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
        var item = Item.CreateItem(article, produced);
        var undated = Item.CreateItem(article);
        await SaveAsync(article, item, undated);

        await using (var context = postgres.CreateContext())
        {
            (await context.Articles.SingleAsync(a => a.Guid == article.Guid)).ShelfLife = TimeSpan.FromDays(30);
            await context.SaveChangesAsync();
        }

        Assert.Equal(produced.AddDays(30), await ExpiresAtAsync(item));
        Assert.Null(await ExpiresAtAsync(undated));

        await using (var context = postgres.CreateContext())
        {
            (await context.Articles.SingleAsync(a => a.Guid == article.Guid)).ShelfLife = null;
            await context.SaveChangesAsync();
        }

        Assert.Null(await ExpiresAtAsync(item));
    }

    private async Task<DateTimeOffset?> ExpiresAtAsync(Item item)
    {
        await using var context = postgres.CreateContext();

        return (await context.Items.AsNoTracking().SingleAsync(i => i.Guid == item.Guid)).ExpiresAt;
    }

    [Fact]
    public async Task TheList_FiltersBeforeAnInstant_AndSortsByExpiry()
    {
        var article = Milk(TimeSpan.FromDays(1));
        var anchor = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var soon = Item.CreateItem(article, anchor);
        var later = Item.CreateItem(article, anchor.AddDays(10));
        var never = Item.CreateItem(article);
        await SaveAsync(article, soon, later, never);

        await using var context = postgres.CreateContext();
        var repository = new ItemRepository(context);

        // The boundary is inclusive.
        var withinTwoDays = await repository.GetManyInfoOrderedByGuidAsync(
            new Pagination(), expiresBefore: anchor.AddDays(1));
        var withinTwelveDays = await repository.GetManyInfoOrderedByGuidAsync(
            new Pagination(), sort: new Sort("expiresat", SortDirection.Descending), expiresBefore: anchor.AddDays(12));

        Assert.Equal([soon.Guid], withinTwoDays.Items.Where(i => i.ExpiresAt >= anchor).Select(i => i.Guid));
        Assert.DoesNotContain(withinTwelveDays.Items, i => i.Guid == never.Guid);
        Assert.Equal([later.Guid, soon.Guid], withinTwelveDays.Items.Where(i => i.ExpiresAt >= anchor).Select(i => i.Guid));

        var dto = withinTwoDays.Items.Single(i => i.Guid == soon.Guid);
        Assert.Equal(anchor, dto.ProducedAt);
        Assert.Equal(anchor.AddDays(1), dto.ExpiresAt);
    }

    [Fact]
    public async Task TheExpiredEvent_ReachesTheOutbox_AsItemExpired_AndTheCreationCarriesTheProductionDate()
    {
        var article = Milk(TimeSpan.FromDays(1));
        var now = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var produced = now.AddDays(-4);
        var item = Item.CreateItem(article, produced);
        await SaveAsync(article, item, ArticleItemEvent.NewItemCreatedEvent(item, now.AddDays(-4), Actor), ItemEvent.NewCreatedEvent(item, now.AddDays(-4), Actor));

        await ExpireAsync(now);

        await using var context = postgres.CreateContext();
        var messages = await context.OutboxMessages.AsNoTracking().Where(m => m.AggregateGuid == item.Guid).ToListAsync();

        var created = JsonSerializer.Deserialize<IntegrationEventMessage>(
            messages.Single(m => m.EventType == "item.created").Body, IntegrationEventJson.Options)!;
        Assert.Equal(produced, created.Data!["producedAt"]!.GetValue<DateTimeOffset>());

        var expired = JsonSerializer.Deserialize<IntegrationEventMessage>(
            messages.Single(m => m.EventType == "item.expired").Body, IntegrationEventJson.Options)!;
        Assert.Equal(produced.AddDays(1), expired.OccurredAt);
        Assert.Equal(FargoCoreWellKnowGuids.SystemActorGuid, expired.ActorGuid);
        Assert.False(expired.Data!.ContainsKey("producedAt"));
    }

    [Fact]
    public async Task TheExpiredEvent_RecordsAndPublishes_WhetherTheItemWasLostOrInsideALostContainer()
    {
        var article = Milk(TimeSpan.FromDays(1));
        var boxArticle = Article.NewArticleContainer(new Name($"Box {Guid.NewGuid()}"));
        var now = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var produced = now.AddDays(-4);

        var box = Item.CreateItem(boxArticle);
        var inBox = Item.CreateItem(article, produced);
        inBox.PlaceInsideContainer(box);
        var lostItem = Item.CreateItem(article, produced);
        lostItem.MarkLost();

        await SaveAsync(article, boxArticle, box, inBox, lostItem);

        // Lose the container, so inBox is inside a lost container while keeping its own active status.
        await using (var context = postgres.CreateContext())
        {
            (await context.Items.SingleAsync(i => i.Guid == box.Guid)).MarkLost();
            await context.SaveChangesAsync();
        }

        await ExpireAsync(now);

        var inBoxEvent = Assert.Single(await ExpiredEventsAsync(inBox));
        Assert.False(inBoxEvent.ExpiredWhileLost);
        Assert.True(inBoxEvent.ExpiredInsideLostContainer);

        var lostEvent = Assert.Single(await ExpiredEventsAsync(lostItem));
        Assert.True(lostEvent.ExpiredWhileLost);
        Assert.False(lostEvent.ExpiredInsideLostContainer);

        await using var read = postgres.CreateContext();
        var message = await read.OutboxMessages.AsNoTracking()
            .Where(m => m.AggregateGuid == inBox.Guid && m.EventType == "item.expired")
            .SingleAsync();
        var published = JsonSerializer.Deserialize<IntegrationEventMessage>(message.Body, IntegrationEventJson.Options)!;
        Assert.True(published.Data!["insideLostContainer"]!.GetValue<bool>());
        Assert.False(published.Data!["whileLost"]!.GetValue<bool>());
    }
}
