using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UnitsNet;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The migration from the maximum area to the maximum volume clears the maximums, because an area has no volume
/// equivalent, and marks every container so the volume inside it is calculated.
/// </summary>
public sealed class ContainerVolumeMigrationTests : IAsyncLifetime
{
    private const string BeforeMigration = "20261202201530_InboxMessages";

    private readonly PostgresFixture postgres = new();

    public Task InitializeAsync() => postgres.StartWithoutMigratingAsync();

    public Task DisposeAsync() => postgres.DisposeAsync();

    [Fact]
    public async Task Migration_ClearsTheMaximumArea_MarksTheContainers_AndSwapsTheTriggers()
    {
        await using var context = postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync();

        context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));

        var shelf = Item.CreateItem(Article.NewArticleContainer(
            new Name("Shelf"), maxVolume: Volume.FromCubicMeters(5)));
        context.Items.Add(shelf);
        await context.SaveChangesAsync();

        // Back to the schema with the area, where a maximum area is written by hand.
        await migrator.MigrateAsync(BeforeMigration);

        Assert.Equal(
            ["tr_item_container_metrics_mark_footprint"],
            await Triggers("%mark_footprint"));

        await context.Database.ExecuteSqlRawAsync(
            "UPDATE article_containers SET max_area_value = 5, max_area_unit = 3");
        await context.Database.ExecuteSqlRawAsync("DELETE FROM item_container_metrics_dirty");

        await migrator.MigrateAsync();

        Assert.Equal(
            [shelf.Guid],
            await context.Database.SqlQueryRaw<Guid>("SELECT container_guid AS \"Value\" FROM item_container_metrics_dirty").ToListAsync());

        Assert.Equal(
            0,
            (await context.Database
                .SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM article_containers WHERE max_volume_value IS NOT NULL OR max_volume_unit IS NOT NULL")
                .ToListAsync()).Single());

        Assert.Empty(await Triggers("%mark_footprint"));
        Assert.Equal(["tr_item_container_metrics_mark_volume"], await Triggers("%mark_volume"));

        async Task<List<string>> Triggers(string pattern)
            => await context.Database
                .SqlQuery<string>($"SELECT tgname AS \"Value\" FROM pg_trigger WHERE tgname LIKE {pattern}")
                .ToListAsync();
    }
}
