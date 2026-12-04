using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Entities.Items;
using Fargo.Core.Entities.Partitions;
using Fargo.Core.Events;
using Fargo.Core.Informations;
using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The migration lets an item event have no capacity band, to hold the partitions changed events of any item. Taking it
/// back removes those events, because the bands are required again, and keeps the capacity events.
/// </summary>
public sealed class ItemPartitionsEventMigrationTests : IAsyncLifetime
{
    private const string BeforeMigration = "20261204191922_RenameItemEvents";

    private readonly PostgresFixture postgres = new();

    public Task InitializeAsync() => postgres.StartWithoutMigratingAsync();

    public Task DisposeAsync() => postgres.DisposeAsync();

    [Fact]
    public async Task Down_RemovesThePartitionsEvents_AndKeepsTheCapacityEvents()
    {
        await using var context = postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync();

        context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));

        var shelf = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf"), UnitsNet.Mass.FromKilograms(10)));
        var tool = Item.CreateItem(Article.NewArticle(new Name("Tool")));
        var at = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        context.Items.AddRange(shelf, tool);
        context.ItemEvents.AddRange(
            ItemEvent.NewCapacityChangedEvent(
                shelf, CapacityBand.None, CapacityBand.Half, UnitsNet.Mass.FromKilograms(5), UnitsNet.Mass.FromKilograms(10), at, Guid.NewGuid()),
            ItemEvent.NewPartitionsChangedEvent(tool, at, Guid.NewGuid()),
            ItemEvent.NewPartitionsChangedEvent(shelf, at, Guid.NewGuid()));
        await context.SaveChangesAsync();

        await migrator.MigrateAsync(BeforeMigration);

        Assert.Equal(
            [1],
            await context.Database.SqlQueryRaw<int>("SELECT item_event_type::int AS \"Value\" FROM item_events").ToListAsync());

        Assert.Equal(
            1,
            (await context.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM events WHERE guid IN (SELECT guid FROM item_events)").ToListAsync()).Single());

        await migrator.MigrateAsync();

        Assert.Equal(
            [ItemEventType.CapacityChanged],
            await context.ItemEvents.AsNoTracking().Select(e => e.ItemEventType).ToListAsync());

        Assert.Equal(
            1,
            (await context.Database.SqlQueryRaw<int>("SELECT COUNT(*)::int AS \"Value\" FROM item_event_types WHERE id = 2").ToListAsync()).Single());
    }
}