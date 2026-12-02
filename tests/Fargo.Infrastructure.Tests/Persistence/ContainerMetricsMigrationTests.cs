using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The migrations that add the stored container figures mark every container that already exists, so the maintenance
/// service calculates them. The data is written with the full schema and kept while the migrations are taken back and
/// applied again, because the entities of the current model no longer fit the older schema.
/// </summary>
public sealed class ContainerMetricsMigrationTests : IAsyncLifetime
{
    private const string BeforeMigration = "20261201201641_DefinedMeasurementUnits";

    private readonly PostgresFixture postgres = new();

    public Task InitializeAsync() => postgres.StartWithoutMigratingAsync();

    public Task DisposeAsync() => postgres.DisposeAsync();

    [Fact]
    public async Task Migration_MarksTheExistingContainers_AndTheTriggersWorkAfterwards()
    {
        await using var context = postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync();

        context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));

        var shelf = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf")));
        var tool = Item.CreateItem(Article.NewArticle(new Name("Tool")));
        tool.PlaceInsideContainer(shelf);
        context.Items.AddRange(shelf, tool);
        await context.SaveChangesAsync();

        // Back to the schema before the figures, and up again with the data in place.
        await migrator.MigrateAsync(BeforeMigration);

        Assert.Empty(await context.Database
            .SqlQueryRaw<string>("SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_name LIKE 'item_container_metrics%'")
            .ToListAsync());

        await migrator.MigrateAsync();

        Assert.Equal(
            [shelf.Guid],
            await context.Database.SqlQueryRaw<Guid>("SELECT container_guid AS \"Value\" FROM item_container_metrics_dirty").ToListAsync());

        // The triggers are live: a new item marks its container again once the marks are taken.
        await context.Database.ExecuteSqlRawAsync("DELETE FROM item_container_metrics_dirty");

        var other = Item.CreateItem(Article.NewArticle(new Name("Other")));
        other.PlaceInsideContainer(await context.Items.Include(i => i.Article).SingleAsync(i => i.Guid == shelf.Guid));
        context.Items.Add(other);
        await context.SaveChangesAsync();

        Assert.Equal(
            [shelf.Guid],
            await context.Database.SqlQueryRaw<Guid>("SELECT container_guid AS \"Value\" FROM item_container_metrics_dirty").ToListAsync());

        await migrator.MigrateAsync(BeforeMigration);

        Assert.Empty(await context.Database
            .SqlQueryRaw<string>("SELECT tgname AS \"Value\" FROM pg_trigger WHERE tgname LIKE 'tr_item_container_metrics%'")
            .ToListAsync());
    }
}