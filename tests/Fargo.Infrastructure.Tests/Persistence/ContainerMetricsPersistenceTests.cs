using Fargo.Application.Commands.Items;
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
/// The stored mass of container contents is written by database triggers and SQL, so it is checked against
/// PostgreSQL.
/// </summary>
public class ContainerMetricsPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

    private static Article WithMass(Article article, double? kilograms)
    {
        if (kilograms is { } kg)
        {
            article.SetMetrics(Mass.FromKilograms(kg), null, null, null);
        }

        return article;
    }

    private static Item NewContainer(double? kilograms = null)
        => Item.CreateItem(WithMass(Article.NewArticleContainer(new Name($"Container {Guid.NewGuid()}")), kilograms));

    private static Item NewItem(double? kilograms)
        => Item.CreateItem(WithMass(Article.NewArticle(new Name($"Thing {Guid.NewGuid()}")), kilograms));

    private async Task SaveAsync(params object[] entities)
    {
        await using var context = postgres.CreateContext();

        context.AddRange(entities);

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Records stock events of an article in containers that are already stored, in a context that tracks them.
    /// </summary>
    private async Task RecordAsync(Article article, Item[] containers, Func<Article, Item[], ArticleItemEvent[]> create)
    {
        await using var context = postgres.CreateContext();

        var loadedArticle = await context.Articles.SingleAsync(a => a.Guid == article.Guid);
        var loadedContainers = new List<Item>();

        foreach (var container in containers)
        {
            loadedContainers.Add(await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == container.Guid));
        }

        context.ArticleItemEvents.AddRange(create(loadedArticle, [.. loadedContainers]));

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Which of the containers are marked for recalculation.
    /// </summary>
    private async Task<HashSet<Guid>> MarkedAsync(params Item[] containers)
    {
        await using var context = postgres.CreateContext();

        var guids = containers.Select(c => c.Guid).ToArray();

        var marked = await context.Database
            .SqlQuery<Guid>($"SELECT container_guid FROM item_container_metrics_dirty WHERE container_guid = ANY({guids}::uuid[])")
            .ToListAsync();

        return [.. marked];
    }

    private async Task ClearMarksAsync(params Item[] containers)
    {
        await using var context = postgres.CreateContext();

        var guids = containers.Select(c => c.Guid).ToArray();

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM item_container_metrics_dirty WHERE container_guid = ANY({guids}::uuid[])");
    }

    private async Task RecalculateAsync(params Item[] containers)
    {
        await using var context = postgres.CreateContext();

        await new ContainerMetricsRepository(context).RecalculateAsync(
            [.. containers.Select(c => c.Guid)], DateTimeOffset.UtcNow);
    }

    private async Task<double?> StoredGramsAsync(Item container)
    {
        await using var context = postgres.CreateContext();

        var stored = await context.Database
            .SqlQuery<double>($"SELECT direct_contained_mass_in_grams AS \"Value\" FROM item_container_metrics WHERE container_guid = {container.Guid}")
            .ToListAsync();

        return stored.Count == 0 ? null : stored[0];
    }

    [Fact]
    public async Task ANewContainer_MarksItself_AndAnItemMarksItsParent()
    {
        var shelf = NewContainer();
        var crate = NewContainer();
        var tool = NewItem(1);
        crate.PlaceInsideContainer(shelf);
        tool.PlaceInsideContainer(crate);

        await SaveAsync(shelf, crate, tool);

        Assert.Equal(new[] { shelf.Guid, crate.Guid }.ToHashSet(), await MarkedAsync(shelf, crate));
    }

    [Fact]
    public async Task MovingAnItem_MarksTheOldAndTheNewParent()
    {
        var from = NewContainer();
        var to = NewContainer();
        var tool = NewItem(1);
        tool.PlaceInsideContainer(from);
        await SaveAsync(from, to, tool);
        await ClearMarksAsync(from, to);

        await using (var context = postgres.CreateContext())
        {
            var moved = await context.Items.SingleAsync(i => i.Guid == tool.Guid);
            var destination = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == to.Guid);
            moved.PlaceInsideContainer(destination);
            await context.SaveChangesAsync();
        }

        Assert.Equal(new[] { from.Guid, to.Guid }.ToHashSet(), await MarkedAsync(from, to));
    }

    [Fact]
    public async Task RemovingAnItem_MarksItsParent()
    {
        var bin = NewContainer();
        var tool = NewItem(1);
        tool.PlaceInsideContainer(bin);
        await SaveAsync(bin, tool);
        await ClearMarksAsync(bin);

        await using (var context = postgres.CreateContext())
        {
            context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == tool.Guid));
            await context.SaveChangesAsync();
        }

        Assert.Equal(new[] { bin.Guid }.ToHashSet(), await MarkedAsync(bin));
    }

    [Fact]
    public async Task AStockEvent_MarksTheContainersItMoves()
    {
        var from = NewContainer();
        var to = NewContainer();
        var sand = WithMass(Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event), 2);
        await SaveAsync(sand, from, to);
        await ClearMarksAsync(from, to);

        await RecordAsync(sand, [from, to], (a, c) => [ArticleItemEvent.NewMovimentEvent(a, c[0], c[1], Scalar.FromAmount(1), Instant, Actor)]);

        Assert.Equal(new[] { from.Guid, to.Guid }.ToHashSet(), await MarkedAsync(from, to));
    }

    [Fact]
    public async Task ChangingTheMassOfAnArticle_MarksTheContainersHoldingIt_AsItemsAndAsStock()
    {
        var withItem = NewContainer();
        var withStock = NewContainer();
        var elsewhere = NewContainer();
        var part = WithMass(Article.NewArticle(new Name($"Part {Guid.NewGuid()}")), 1);
        var sand = WithMass(Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event), 2);
        var partItem = Item.CreateItem(part);
        partItem.PlaceInsideContainer(withItem);
        await SaveAsync(sand, withItem, withStock, elsewhere, partItem);
        await RecordAsync(sand, [withStock], (a, c) => [ArticleItemEvent.NewCreationEvent(a, c[0], Scalar.FromAmount(3), Instant, Actor)]);
        await ClearMarksAsync(withItem, withStock, elsewhere);

        await using (var context = postgres.CreateContext())
        {
            (await context.Articles.SingleAsync(a => a.Guid == part.Guid)).SetMetrics(Mass.FromKilograms(5), null, null, null);
            (await context.Articles.SingleAsync(a => a.Guid == sand.Guid)).SetMetrics(Mass.FromKilograms(7), null, null, null);
            await context.SaveChangesAsync();
        }

        Assert.Equal(new[] { withItem.Guid, withStock.Guid }.ToHashSet(), await MarkedAsync(withItem, withStock, elsewhere));
    }

    [Fact]
    public async Task DeletingAContainer_WithItsItems_LeavesNoFigureAndNoError()
    {
        var shelf = NewContainer();
        var crate = NewContainer();
        var tool = NewItem(1);
        crate.PlaceInsideContainer(shelf);
        tool.PlaceInsideContainer(crate);
        await SaveAsync(shelf, crate, tool);
        await RecalculateAsync(shelf, crate);

        await using (var context = postgres.CreateContext())
        {
            context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == crate.Guid));
            await context.SaveChangesAsync();
        }

        Assert.Null(await StoredGramsAsync(crate));
        Assert.Contains(shelf.Guid, await MarkedAsync(shelf));

        // The marks of the vanished containers are taken and dropped without a figure.
        await using var drain = postgres.CreateContext();
        var repository = new ContainerMetricsRepository(drain);
        var taken = await repository.TakeMarkedContainersAsync(10_000);
        await repository.RecalculateAsync(taken, DateTimeOffset.UtcNow);

        Assert.Null(await StoredGramsAsync(crate));
        Assert.Equal(0, (await new ItemRepository(drain).GetContentsMassAsync(crate.Guid, true)).Total.Grams);
    }

    [Fact]
    public async Task Recalculating_StoresTheDirectMassOfEachContainer_WithItemsAndEventStock()
    {
        var shelf = NewContainer(5);
        var crate = NewContainer(1);
        var anvil = NewItem(20);
        var mystery = NewItem(null);
        var sand = WithMass(Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event), 2);
        var water = Article.NewArticle(new Name($"Water {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        crate.PlaceInsideContainer(shelf);
        anvil.PlaceInsideContainer(shelf);
        mystery.PlaceInsideContainer(crate);
        await SaveAsync(sand, water, shelf, crate, anvil, mystery);
        await RecordAsync(sand, [crate, shelf], (a, c) =>
        [
            ArticleItemEvent.NewCreationEvent(a, c[0], Scalar.FromAmount(3), Instant, Actor),
            ArticleItemEvent.NewMovimentEvent(a, c[0], c[1], Scalar.FromAmount(1), Instant.AddMinutes(1), Actor),
        ]);
        await RecordAsync(water, [crate], (a, c) => [ArticleItemEvent.NewCreationEvent(a, c[0], Scalar.FromAmount(4), Instant, Actor)]);

        await RecalculateAsync(shelf, crate);

        // The shelf: the crate (1 kg), the anvil (20 kg) and the 1 unit of sand moved onto it (2 kg).
        Assert.Equal(23_000, await StoredGramsAsync(shelf));

        // The crate: 2 units of sand (4 kg); the item and the water have no mass.
        Assert.Equal(4_000, await StoredGramsAsync(crate));
    }

    [Fact]
    public async Task AStockNet_ThatIsZeroOrNegative_CountsAsNothing()
    {
        var bin = NewContainer();
        var other = NewContainer();
        var overdrawn = NewContainer();
        var sand = WithMass(Article.NewArticle(new Name($"Sand {Guid.NewGuid()}"), ArticleTrackingMode.Event), 2);
        await SaveAsync(sand, bin, other, overdrawn);
        await RecordAsync(sand, [bin, other, overdrawn], (a, c) =>
        [
            ArticleItemEvent.NewCreationEvent(a, c[0], Scalar.FromAmount(3), Instant, Actor),
            ArticleItemEvent.NewMovimentEvent(a, c[0], c[1], Scalar.FromAmount(3), Instant.AddMinutes(1), Actor),
            ArticleItemEvent.NewDeletionEvent(a, c[1], Scalar.FromAmount(3), Instant.AddMinutes(2), Actor),
            ArticleItemEvent.NewDeletionEvent(a, c[2], Scalar.FromAmount(2), Instant.AddMinutes(2), Actor),
        ]);

        await RecalculateAsync(bin, other, overdrawn);

        Assert.Equal(0, await StoredGramsAsync(bin));
        Assert.Equal(0, await StoredGramsAsync(other));
        Assert.Equal(0, await StoredGramsAsync(overdrawn));
    }

    [Fact]
    public async Task ReadingContents_SumsTheStoredFigures_OfTheContainerAndItsDescendants()
    {
        var shelf = NewContainer(5);
        var crate = NewContainer(1);
        var anvil = NewItem(20);
        var mystery = NewItem(null);
        crate.PlaceInsideContainer(shelf);
        anvil.PlaceInsideContainer(shelf);
        mystery.PlaceInsideContainer(crate);
        await SaveAsync(shelf, crate, anvil, mystery);
        await RecalculateAsync(shelf, crate);
        await ClearMarksAsync(shelf, crate);

        await using var context = postgres.CreateContext();
        var repository = new ItemRepository(context);

        var direct = await repository.GetContentsMassAsync(shelf.Guid, includeDescendants: false);
        var all = await repository.GetContentsMassAsync(shelf.Guid, includeDescendants: true);

        Assert.Equal(21_000, direct.Total.Grams, 6);
        Assert.Equal(0, direct.UnknownMassCount);
        Assert.Equal(21_000, all.Total.Grams, 6);
        Assert.Equal(1, all.UnknownMassCount);
    }

    [Fact]
    public async Task ReadingContents_UsesTheStoredFigure_WhileNothingIsMarked()
    {
        var bin = NewContainer();
        var tool = NewItem(3);
        tool.PlaceInsideContainer(bin);
        await SaveAsync(bin, tool);
        await RecalculateAsync(bin);
        await ClearMarksAsync(bin);

        await using (var context = postgres.CreateContext())
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE item_container_metrics SET direct_contained_mass_in_grams = 123 WHERE container_guid = {bin.Guid}");
        }

        await using var read = postgres.CreateContext();

        var contents = await new ItemRepository(read).GetContainerContentsAsync(bin.Guid);

        Assert.Equal(123, contents!.Mass.Total.Grams);
    }

    [Fact]
    public async Task ReadingContents_CalculatesAMarkedContainerOnTheSpot_AndAMissingFigure()
    {
        var bin = NewContainer();
        var tool = NewItem(3);
        tool.PlaceInsideContainer(bin);
        await SaveAsync(bin, tool);

        // Marked and without a figure yet.
        await using (var first = postgres.CreateContext())
        {
            var contents = await new ItemRepository(first).GetContainerContentsAsync(bin.Guid);

            Assert.Equal(3_000, contents!.Mass.Total.Grams, 6);
        }

        await RecalculateAsync(bin);
        await ClearMarksAsync(bin);

        // A change marks the container again: the stored figure is stale and is not used.
        await using (var context = postgres.CreateContext())
        {
            context.Items.Remove(await context.Items.SingleAsync(i => i.Guid == tool.Guid));
            await context.SaveChangesAsync();
        }

        await using var second = postgres.CreateContext();

        Assert.Equal(0, (await new ItemRepository(second).GetContainerContentsAsync(bin.Guid))!.Mass.Total.Grams);
    }

    [Fact]
    public async Task ReadingContents_OfAnItemThatIsNotAContainer_IsNull()
    {
        var tool = NewItem(1);
        await SaveAsync(tool);

        await using var context = postgres.CreateContext();
        var repository = new ItemRepository(context);

        Assert.Null(await repository.GetContainerContentsAsync(tool.Guid));
        Assert.Equal(ContentsMass.Zero, await repository.GetContentsMassAsync(tool.Guid, true));
    }

    [Fact]
    public async Task ReadingContents_ReportsTheOldestFigure()
    {
        var shelf = NewContainer();
        var crate = NewContainer();
        crate.PlaceInsideContainer(shelf);
        await SaveAsync(shelf, crate);
        await RecalculateAsync(shelf, crate);
        await ClearMarksAsync(shelf, crate);

        var oldest = DateTimeOffset.UtcNow.AddHours(-3);

        await using var context = postgres.CreateContext();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE item_container_metrics SET calculated_at = {oldest} WHERE container_guid = {crate.Guid}");

        var contents = await new ItemRepository(context).GetContainerContentsAsync(shelf.Guid);

        Assert.Equal(oldest.ToUnixTimeMilliseconds(), contents!.CalculatedAt.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task ChangingTheMassOfAnArticle_ChangesTheContents_OnceRecalculated()
    {
        var bin = NewContainer();
        var part = WithMass(Article.NewArticle(new Name($"Part {Guid.NewGuid()}")), 1);
        var partItem = Item.CreateItem(part);
        partItem.PlaceInsideContainer(bin);
        await SaveAsync(bin, partItem);
        await RecalculateAsync(bin);
        await ClearMarksAsync(bin);

        await using (var context = postgres.CreateContext())
        {
            (await context.Articles.SingleAsync(a => a.Guid == part.Guid)).SetMetrics(Mass.FromKilograms(4), null, null, null);
            await context.SaveChangesAsync();
        }

        await using var read = postgres.CreateContext();

        Assert.Equal(4_000, (await new ItemRepository(read).GetContentsMassAsync(bin.Guid, false)).Total.Grams, 6);
    }

    [Fact]
    public async Task TheRecalculationCommand_ClearsTheMarks_AndStoresTheFigures()
    {
        var bin = NewContainer();
        var tool = NewItem(3);
        tool.PlaceInsideContainer(bin);
        await SaveAsync(bin, tool);

        await using var context = postgres.CreateContext();

        var handler = new RecalculateContainerMetricsCommandHandler(
            new ContainerMetricsRepository(context), new ItemRepository(context), new ItemEventRepository(context), TimeProvider.System);

        // Other tests leave marks too; take until none are left.
        while (await handler.HandleAsync(new RecalculateContainerMetricsCommand(500)) > 0)
        {
        }

        Assert.Empty(await MarkedAsync(bin));
        Assert.Equal(3_000, await StoredGramsAsync(bin));
    }

    [Fact]
    public async Task TwoRecalculations_NeverTakeTheSameContainer()
    {
        var bins = Enumerable.Range(0, 20).Select(_ => NewContainer()).ToArray();
        await SaveAsync([.. bins]);

        await using var firstContext = postgres.CreateContext();
        await using var secondContext = postgres.CreateContext();
        await using var firstTransaction = await firstContext.Database.BeginTransactionAsync();
        await using var secondTransaction = await secondContext.Database.BeginTransactionAsync();

        var first = await new ContainerMetricsRepository(firstContext).TakeMarkedContainersAsync(5);

        // The second takes while the first still holds its rows: it gets others, not the same ones.
        var second = await new ContainerMetricsRepository(secondContext).TakeMarkedContainersAsync(5);

        Assert.Equal(5, first.Count);
        Assert.Equal(5, second.Count);
        Assert.Empty(first.Intersect(second));
    }

    [Fact]
    public async Task ARolledBackRecalculation_PutsTheMarksBack()
    {
        var bin = NewContainer();
        await SaveAsync(bin);

        await using (var context = postgres.CreateContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync();

            await new ContainerMetricsRepository(context).TakeMarkedContainersAsync(100_000);

            await transaction.RollbackAsync();
        }

        Assert.Contains(bin.Guid, await MarkedAsync(bin));
    }

    [Fact]
    public async Task Reconciling_RepairsACorruptedFigure_AndCreatesAMissingOne()
    {
        var corrupted = NewContainer();
        var missing = NewContainer();
        var tool = NewItem(2);
        var other = NewItem(3);
        tool.PlaceInsideContainer(corrupted);
        other.PlaceInsideContainer(missing);
        await SaveAsync(corrupted, missing, tool, other);
        await RecalculateAsync(corrupted);

        await using (var context = postgres.CreateContext())
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE item_container_metrics SET direct_contained_mass_in_grams = 999999 WHERE container_guid = {corrupted.Guid}");
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM item_container_metrics WHERE container_guid = {missing.Guid}");
        }

        await using (var context = postgres.CreateContext())
        {
            // A small batch, so the walk over every container takes several steps.
            var handler = new ReconcileContainerMetricsCommandHandler(new ContainerMetricsRepository(context), TimeProvider.System);

            Assert.True(await handler.HandleAsync(new ReconcileContainerMetricsCommand(3)) >= 2);
        }

        Assert.Equal(2_000, await StoredGramsAsync(corrupted));
        Assert.Equal(3_000, await StoredGramsAsync(missing));
    }

    [Fact]
    public async Task ACapacityCheck_CountsTheContentsOfNestedContainers()
    {
        var shelf = Item.CreateItem(Article.NewArticleContainer(new Name($"Shelf {Guid.NewGuid()}"), Mass.FromKilograms(10)));
        var crate = NewContainer();
        var anvil = NewItem(8);
        crate.PlaceInsideContainer(shelf);
        anvil.PlaceInsideContainer(crate);
        await SaveAsync(shelf, crate, anvil);

        await using var context = postgres.CreateContext();
        var service = new ItemService(new ItemRepository(context));
        var loaded = await context.Items.Include(i => i.Article).ThenInclude(a => a.Container).SingleAsync(i => i.Guid == shelf.Guid);

        // 8 kg are already inside, in the crate: 2 more fit, 3 do not.
        await service.ValidateMassCapacityAsync(loaded, new ContentsMass(Mass.FromKilograms(2), 0));

        await Assert.ThrowsAsync<FargoCoreException>(
            () => service.ValidateMassCapacityAsync(loaded, new ContentsMass(Mass.FromKilograms(3), 0)));
    }
}
