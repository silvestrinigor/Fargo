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
/// The volume of container contents is calculated and stored by SQL, so it is checked against PostgreSQL.
/// </summary>
public class ContainerVolumePersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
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

    private static Item Floor(double? maxCubicMeters = null)
        => Item.CreateItem(Article.NewArticleContainer(
            new Name($"Floor {Guid.NewGuid()}"),
            maxVolume: maxCubicMeters is { } m3 ? Volume.FromCubicMeters(m3) : null));

    /// <summary>
    /// An item of an article that is <paramref name="x"/> by <paramref name="y"/> meters and one meter high, or without a volume.
    /// </summary>
    private static Item Thing(double? x, double? y)
    {
        var article = Article.NewArticle(new Name($"Thing {Guid.NewGuid()}"));
        article.SetMetrics(
            null,
            x is { } lx ? Length.FromMeters(lx) : null,
            y is { } ly ? Length.FromMeters(ly) : null,
            Length.FromMeters(1));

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

    private async Task<ContentsVolume> DirectVolumeAsync(Item container)
    {
        await using var context = postgres.CreateContext();

        return await new ItemRepository(context).GetDirectContentsVolumeAsync(container.Guid);
    }

    [Fact]
    public async Task TheDirectVolume_IsTheSumOfTheVolumes_AndUnknownVolumesAreCounted()
    {
        var floor = Floor();
        await SaveAsync(floor);

        await AddToAsync(floor, Thing(2, 3), Thing(1, 1), Thing(1, null), Thing(null, null));

        var volume = await DirectVolumeAsync(floor);

        Assert.Equal(7, volume.Total.CubicMeters, 6);
        Assert.Equal(2, volume.UnknownVolumeCount);
    }

    [Fact]
    public async Task WhatIsInsideANestedContainer_AddsNothingToTheOuterContainer()
    {
        var floor = Floor();
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name($"Crate {Guid.NewGuid()}")));
        crate.Article.SetMetrics(null, Length.FromMeters(1), Length.FromMeters(2), Length.FromMeters(1));

        crate.PlaceInsideContainer(floor);

        await SaveAsync(floor, crate);

        await AddToAsync(crate, Thing(10, 10));

        Assert.Equal(2, (await DirectVolumeAsync(floor)).Total.CubicMeters, 6);
        Assert.Equal(100, (await DirectVolumeAsync(crate)).Total.CubicMeters, 6);
    }

    [Fact]
    public async Task EventStock_CountsItsNetQuantityTimesTheVolume()
    {
        var floor = Floor();
        var other = Floor();
        var tiles = Article.NewArticle(new Name($"Tiles {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        tiles.SetMetrics(null, Length.FromMeters(0.5), Length.FromMeters(0.5), Length.FromMeters(1));
        var plain = Article.NewArticle(new Name($"Plain {Guid.NewGuid()}"), ArticleTrackingMode.Event);
        await SaveAsync(tiles, plain, floor, other);

        await using (var context = postgres.CreateContext())
        {
            var loadedTiles = await context.Articles.SingleAsync(a => a.Guid == tiles.Guid);
            var loadedPlain = await context.Articles.SingleAsync(a => a.Guid == plain.Guid);
            var loadedFloor = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == floor.Guid);
            var loadedOther = await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == other.Guid);

            context.ArticleItemEvents.AddRange(
                ArticleItemEvent.NewAddedEvent(loadedTiles, loadedFloor, Scalar.FromAmount(40), Instant, Actor),
                ArticleItemEvent.NewMovedEvent(loadedTiles, loadedFloor, loadedOther, Scalar.FromAmount(8), Instant.AddMinutes(1), Actor),
                ArticleItemEvent.NewAddedEvent(loadedPlain, loadedFloor, Scalar.FromAmount(5), Instant, Actor));

            await context.SaveChangesAsync();
        }

        // 32 tiles of 0.25 m3 are left on the floor, and the plain stock has no volume.
        var volume = await DirectVolumeAsync(floor);
        Assert.Equal(8, volume.Total.CubicMeters, 6);
        Assert.Equal(1, volume.UnknownVolumeCount);

        Assert.Equal(2, (await DirectVolumeAsync(other)).Total.CubicMeters, 6);
    }

    [Fact]
    public async Task TheStoredFigure_HoldsTheVolume_AndTheReadUsesItWhileNothingIsMarked()
    {
        var floor = Floor();
        await SaveAsync(floor);

        await AddToAsync(floor, Thing(2, 2));

        await RecalculateAsync(floor);

        await ClearMarksAsync(floor);

        await using (var context = postgres.CreateContext())
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE item_container_metrics SET direct_contained_volume_in_cubic_millimeters = 123000000000 WHERE container_guid = {floor.Guid}");
        }

        Assert.Equal(123, (await DirectVolumeAsync(floor)).Total.CubicMeters, 6);
    }

    [Fact]
    public async Task ChangingTheDimensionsOfAnArticle_MarksItsContainers_AndTheNewVolumeIsRead()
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
                .SetMetrics(null, Length.FromMeters(3), Length.FromMeters(4), Length.FromMeters(1));
            await context.SaveChangesAsync();
        }

        await using var check = postgres.CreateContext();
        var marked = await check.Database
            .SqlQuery<Guid>($"SELECT container_guid FROM item_container_metrics_dirty WHERE container_guid = {floor.Guid}")
            .ToListAsync();

        Assert.Equal([floor.Guid], marked);
        Assert.Equal(12, (await DirectVolumeAsync(floor)).Total.CubicMeters, 6);
    }

    [Fact]
    public async Task ChangingTheUnitOfADimension_WithoutChangingItsSize_MarksNothing()
    {
        var floor = Floor();
        var thing = Thing(1, 1);
        await SaveAsync(floor);

        await AddToAsync(floor, thing);

        await RecalculateAsync(floor);

        await ClearMarksAsync(floor);

        await using (var context = postgres.CreateContext())
        {
            // The length is written in another unit but is the same size, so the volume does not change.
            (await context.Articles.Include(a => a.Dimension).SingleAsync(a => a.Guid == thing.ArticleGuid))
                .SetMetrics(null, Length.FromCentimeters(100), Length.FromMeters(1), Length.FromMeters(1));
            await context.SaveChangesAsync();
        }

        await using var check = postgres.CreateContext();
        Assert.Empty(await check.Database
            .SqlQuery<Guid>($"SELECT container_guid FROM item_container_metrics_dirty WHERE container_guid = {floor.Guid}")
            .ToListAsync());
    }

    [Fact]
    public async Task TheMaximumVolume_IsStoredWithItsUnit_AndReadBack()
    {
        var floor = Item.CreateItem(Article.NewArticleContainer(
            new Name($"Floor {Guid.NewGuid()}"), Mass.FromKilograms(100), maxVolume: Volume.FromCubicFeet(50)));
        await SaveAsync(floor);

        await using var context = postgres.CreateContext();
        var container = await context.Articles.Include(a => a.Container).Select(a => a.Container!)
            .SingleAsync(c => c.ArticleGuid == floor.ArticleGuid);
        var cubicMillimeters = await context.Database
            .SqlQuery<double>($"SELECT max_volume_in_cubic_millimeters AS \"Value\" FROM article_containers WHERE article_guid = {floor.ArticleGuid}")
            .SingleAsync();

        Assert.Equal(Volume.FromCubicFeet(50), container.MaxVolume);
        Assert.Equal(Mass.FromKilograms(100), container.MaxMass);
        Assert.Equal(50 * 28_316_846.592, cubicMillimeters, 3);
    }

    [Fact]
    public async Task ACapacityCheck_CountsTheDirectContentsOnly()
    {
        var floor = Floor(10);
        var crate = Item.CreateItem(Article.NewArticleContainer(new Name($"Crate {Guid.NewGuid()}")));
        crate.Article.SetMetrics(null, Length.FromMeters(2), Length.FromMeters(2), Length.FromMeters(1));

        crate.PlaceInsideContainer(floor);

        await SaveAsync(floor, crate);

        await AddToAsync(crate, Thing(50, 50));

        await AddToAsync(floor, Thing(2, 3));

        await using var context = postgres.CreateContext();
        var service = new ItemService(new ItemRepository(context));
        var loaded = await context.Items.Include(i => i.Article).ThenInclude(a => a.Container).SingleAsync(i => i.Guid == floor.Guid);

        // 4 m3 (the crate) and 6 m3 (a thing) are on the floor: 10 m3. What is inside the crate does not count.
        await service.ValidateVolumeCapacityAsync(loaded, new ContentsVolume(Volume.Zero, 0));

        await Assert.ThrowsAsync<FargoCoreException>(
            () => service.ValidateVolumeCapacityAsync(loaded, new ContentsVolume(Volume.FromCubicMeters(0.5), 0)));
    }
}
