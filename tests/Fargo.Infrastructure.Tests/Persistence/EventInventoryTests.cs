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
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The inventory of event-tracked stock is raw SQL over the item events, so it is checked against PostgreSQL.
/// </summary>
public class EventInventoryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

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

    private static async Task<(Article Sand, Item A, Item B)> SeedAsync(FargoDbContext context)
    {
        var sand = Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        var a = Item.CreateItem(Article.NewArticleContainer(new Name($"A {Guid.NewGuid()}")));
        var b = Item.CreateItem(Article.NewArticleContainer(new Name($"B {Guid.NewGuid()}")));
        context.Articles.Add(sand);

        context.Items.AddRange(a, b);

        // Creation of 100 in A, transfer of 40 to B, deletion of 10 from B.
        context.StockEvents.AddRange(StockEvents.All(
            StockEvents.Added(sand, a, Qty(100), Start, Actor),
            StockEvents.Moved(sand, a, b, Qty(40), Start.AddMinutes(1), Actor),
            StockEvents.Removed(sand, b, Qty(10), Start.AddMinutes(2), Actor)));

        await context.SaveChangesAsync();

        return (sand, a, b);
    }

    [Fact]
    public async Task EveryEventType_ShouldCountTowardTheInventory()
    {
        await using var context = postgres.CreateContext();
        var (sand, a, b) = await SeedAsync(context);
        var articles = new ArticleRepository(context);
        var items = new ItemRepository(context);

        var total = await articles.GetEventInventoryInfoByGuidAsync(sand.Guid);
        var inA = await items.GetEventInventoryInfoByGuidAsync(a.Guid, includeDescendents: false);
        var inB = await items.GetEventInventoryInfoByGuidAsync(b.Guid, includeDescendents: false);
        var afterCreation = await articles.GetEventInventoryInfoByGuidAsync(sand.Guid, at: Start);

        Assert.Equal(90, total.Active);
        Assert.Equal(60, Assert.Single(inA).TotalCount);
        Assert.Equal(30, Assert.Single(inB).TotalCount);
        Assert.Equal(100, afterCreation.Active);
    }

    [Fact]
    public async Task TheStockInsideADeletedContainer_ShouldLeaveTheInventory()
    {
        await using var context = postgres.CreateContext();
        var (sand, a, b) = await SeedAsync(context);
        var articles = new ArticleRepository(context);

        // A request loads only the container, so the database deletes its events: when tracked, EF would delete their
        // base rows after the trigger already did.
        context.ChangeTracker.Clear();

        context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == b.Guid));

        await context.SaveChangesAsync();

        // Container B held 30 at the end, and is gone, so only the 60 left in A count.
        var total = await articles.GetEventInventoryInfoByGuidAsync(sand.Guid);

        Assert.Equal(60, total.Active);

        // The stock events of B went with it; A keeps its own: the addition and the move to B.
        Assert.False(await context.StockEvents.AnyAsync(e => e.ContainerGuid == b.Guid));
        Assert.Equal(2, await context.StockEvents.CountAsync(e => e.ArticleGuid == sand.Guid && e.ContainerGuid == a.Guid));
    }
}
