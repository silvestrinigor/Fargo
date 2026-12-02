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
/// The floor space of container contents is calculated and stored by SQL, so it is checked against PostgreSQL.
/// </summary>
public class ContainerAreaPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

    private static Item Floor(double? maxSquareMeters = null)
        => Item.CreateItem(Article.NewArticleContainer(
            new Name($"Floor {Guid.NewGuid()}"),
            maxArea: maxSquareMeters is { } m2 ? Area.FromSquareMeters(m2) : null));

    /// <summary>
    /// An item of an article that is <paramref name="x"/> by <paramref name="y"/> meters, or without a footprint.
    /// </summary>
    private static Item Thing(double? x, double? y)
    {
        var article = Article.NewArticle(new Name($"Thing {Guid.NewGuid()}"));
        article.SetMetrics(
            null,
            x is { } lx ? Length.FromMeters(lx) : null,
            y is { } ly ? Length.FromMeters(ly) : null,
            null);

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

    private async Task RecalculateAsync(params Item[] containers)
    {
        await using var context = postgres.CreateContext();

        await new ContainerMetricsRepository(context).RecalculateAsync(
            [.. containers.Select(c => c.Guid)], DateTimeOffset.UtcNow);
    }

    private async Task ClearMarksAsync(params Item[] containers)
    {
        await using var context = postgres.CreateContext();

        var guids = containers.Select(c => c.Guid).ToArray();

        await context.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM item_container_metrics_dirty WHERE container_guid = ANY({guids}::uuid[])");
    }

    private async Task<ContentsArea> DirectAreaAsync(Item container)
    {
        await using var context = postgres.CreateContext();

        return await new ItemRepository(context).GetDirectContentsAreaAsync(container.Guid);
    }

    [Fact]
    public async Task TheDirectArea_IsTheSumOfTheFootprints_AndUnknownFootprintsAreCounted()
    {
        var floor = Floor();
        await SaveAsync(floor);
        await AddToAsync(floor, Thing(2, 3), Thing(1, 1), Thing(1, null), Thing(null, null));

        var area = await DirectAreaAsync(floor);

        Assert.Equal(7, area.Total.SquareMeters, 6);
        Assert.Equal(2, area.UnknownAreaCount);
    }

    [Fact]
    public async Task WhatIsInsideANestedContainer_TakesNoFloorSpaceOfItsOwn()
    {
        var floor = Floor();
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name($"Crate {Guid.NewGuid()}")));
        crate.Article.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(2), null);
        crate.PlaceInsideContainer(floor);
        await SaveAsync(floor, crate);
        await AddToAsync(crate, Thing(10, 10));

        Assert.Equal(2, (await DirectAreaAsync(floor)).Total.SquareMeters, 6);
        Assert.Equal(100, (await DirectAreaAsync(crate)).Total.SquareMeters, 6);
    }

    [Fact]
    public async Task EventStock_CountsItsNetQuantityTimesTheFootprint()
    {
        var floor = Floor();
        var other = Floor();
        var tiles = Article.NewArticle(new Name($"Tiles {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        tiles.SetMetrics(null, Length.FromMeters(0.5), Length.FromMeters(0.5), null);
        var plain = Article.NewArticle(new Name($"Plain {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        await SaveAsync(tiles, plain, floor, other);

        await using (var context = postgres.CreateContext())
        {
            var loadedTiles = await context.Articles.SingleAsync(a => a.Guid == tiles.Guid);
            var loadedPlain = await context.Articles.SingleAsync(a => a.Guid == plain.Guid);
            var loadedFloor = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == floor.Guid);
            var loadedOther = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == other.Guid);

            context.ItemEvents.AddRange(
                ItemEvent.NewCreationEvent(loadedTiles, loadedFloor, Scalar.FromAmount(40), Instant, Actor),
                ItemEvent.NewMovimentEvent(loadedTiles, loadedFloor, loadedOther, Scalar.FromAmount(8), Instant.AddMinutes(1), Actor),
                ItemEvent.NewCreationEvent(loadedPlain, loadedFloor, Scalar.FromAmount(5), Instant, Actor));

            await context.SaveChangesAsync();
        }

        // 32 tiles of 0.25 m2 are left on the floor, and the plain stock has no footprint.
        var area = await DirectAreaAsync(floor);
        Assert.Equal(8, area.Total.SquareMeters, 6);
        Assert.Equal(1, area.UnknownAreaCount);

        Assert.Equal(2, (await DirectAreaAsync(other)).Total.SquareMeters, 6);
    }

    [Fact]
    public async Task TheStoredFigure_HoldsTheArea_AndTheReadUsesItWhileNothingIsMarked()
    {
        var floor = Floor();
        await SaveAsync(floor);
        await AddToAsync(floor, Thing(2, 2));
        await RecalculateAsync(floor);
        await ClearMarksAsync(floor);

        await using (var context = postgres.CreateContext())
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE item_container_metrics SET direct_contained_area_in_square_millimeters = 123000000 WHERE container_guid = {floor.Guid}");
        }

        Assert.Equal(123, (await DirectAreaAsync(floor)).Total.SquareMeters, 6);
    }

    [Fact]
    public async Task ChangingTheDimensionsOfAnArticle_MarksItsContainers_AndTheNewFootprintIsRead()
    {
        var floor = Floor();
        var thing = Thing(1, 1);
        await SaveAsync(floor);
        await AddToAsync(floor, thing);
        await RecalculateAsync(floor);
        await ClearMarksAsync(floor);

        await using (var context = postgres.CreateContext())
        {
            (await context.Articles.Include(a => a.Dimension).SingleAsync(a => a.Guid == thing.ArticleGuid))
                .SetMetrics(null, Length.FromMeters(3), Length.FromMeters(4), null);
            await context.SaveChangesAsync();
        }

        await using var check = postgres.CreateContext();
        var marked = await check.Database
            .SqlQuery<Guid>($"SELECT container_guid FROM item_container_metrics_dirty WHERE container_guid = {floor.Guid}")
            .ToListAsync();

        Assert.Equal([floor.Guid], marked);
        Assert.Equal(12, (await DirectAreaAsync(floor)).Total.SquareMeters, 6);
    }

    [Fact]
    public async Task ChangingAnUnrelatedDimension_MarksNothing()
    {
        var floor = Floor();
        var thing = Thing(1, 1);
        await SaveAsync(floor);
        await AddToAsync(floor, thing);
        await RecalculateAsync(floor);
        await ClearMarksAsync(floor);

        await using (var context = postgres.CreateContext())
        {
            // Only the height changes: the footprint does not.
            (await context.Articles.Include(a => a.Dimension).SingleAsync(a => a.Guid == thing.ArticleGuid))
                .SetMetrics(null, Length.FromMeters(1), Length.FromMeters(1), Length.FromMeters(9));
            await context.SaveChangesAsync();
        }

        await using var check = postgres.CreateContext();
        Assert.Empty(await check.Database
            .SqlQuery<Guid>($"SELECT container_guid FROM item_container_metrics_dirty WHERE container_guid = {floor.Guid}")
            .ToListAsync());
    }

    [Fact]
    public async Task TheMaximumArea_IsStoredWithItsUnit_AndReadBack()
    {
        var floor = Item.CreateItem(Article.NewArticleContainer(
            new Name($"Floor {Guid.NewGuid()}"), Mass.FromKilograms(100), maxArea: Area.FromSquareFeet(50)));
        await SaveAsync(floor);

        await using var context = postgres.CreateContext();
        var container = await context.Articles.Include(a => a.Container).Select(a => a.Container!)
            .SingleAsync(c => c.ArticleGuid == floor.ArticleGuid);
        var squareMillimeters = await context.Database
            .SqlQuery<double>($"SELECT max_area_in_square_millimeters AS \"Value\" FROM article_containers WHERE article_guid = {floor.ArticleGuid}")
            .SingleAsync();

        Assert.Equal(Area.FromSquareFeet(50), container.MaxArea);
        Assert.Equal(Mass.FromKilograms(100), container.MaxMass);
        Assert.Equal(50 * 92_903.04, squareMillimeters, 3);
    }

    [Fact]
    public async Task ACapacityCheck_CountsTheDirectContentsOnly()
    {
        var floor = Floor(10);
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name($"Crate {Guid.NewGuid()}")));
        crate.Article.SetMetrics(null, Length.FromMeters(2), Length.FromMeters(2), null);
        crate.PlaceInsideContainer(floor);
        await SaveAsync(floor, crate);
        await AddToAsync(crate, Thing(50, 50));
        await AddToAsync(floor, Thing(2, 3));

        await using var context = postgres.CreateContext();
        var service = new ItemService(new ItemRepository(context));
        var loaded = await context.Items.Include(i => i.Article).ThenInclude(a => a.Container).SingleAsync(i => i.Guid == floor.Guid);

        // 4 m2 (the crate) and 6 m2 (a thing) are on the floor: 10 m2. What is inside the crate does not count.
        await service.ValidateAreaCapacityAsync(loaded, new ContentsArea(Area.Zero, 0));

        await Assert.ThrowsAsync<FargoCoreException>(
            () => service.ValidateAreaCapacityAsync(loaded, new ContentsArea(Area.FromSquareMeters(0.5), 0)));
    }
}
