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
/// The migration copies the history the existing items have in the stock ledger into the item events, and moves the
/// expiry out of the ledger. Taking it back puts the expiry back in the ledger and removes the copied history.
/// </summary>
public sealed class ItemLifecycleEventsMigrationTests : IAsyncLifetime
{
    private const string BeforeMigration = "20261204200224_ItemPartitionsChangedEvent";

    private readonly PostgresFixture postgres = new();

    public Task InitializeAsync() => postgres.StartWithoutMigratingAsync();

    public Task DisposeAsync() => postgres.DisposeAsync();

    [Fact]
    public async Task Up_CopiesTheHistoryOfTheExistingItems_AndDown_PutsTheExpiryBackInTheLedger()
    {
        await using var context = postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync();

        context.Partitions.Add(Partition.CreateGlobalPartition(new Name("global")));

        var shelf = Item.CreateItem(Article.NewArticleContainer(new Name("Shelf"), UnitsNet.Mass.FromKilograms(10)));
        var tool = Item.CreateItem(Article.NewArticle(new Name("Tool")));
        var gone = Item.CreateItem(tool.Article);
        var actor = Guid.NewGuid();
        var at = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        context.Items.AddRange(shelf, tool, gone);

        await context.SaveChangesAsync();

        tool.PlaceInsideContainer(shelf);
        context.ArticleItemEvents.AddRange(
            ArticleItemEvent.NewItemCreatedEvent(tool, at, actor),
            ArticleItemEvent.NewItemMovedEvent(tool, null, at.AddMinutes(1), actor),
            ArticleItemEvent.NewItemCreatedEvent(gone, at, actor));

        context.ItemEvents.Add(ItemEvent.NewExpiredEvent(tool, at.AddMinutes(2), whileLost: false, insideLostContainer: false));

        await context.SaveChangesAsync();

        context.Items.Remove(gone);

        await context.SaveChangesAsync();

        await migrator.MigrateAsync(BeforeMigration);

        Assert.Empty(await Ints(context, "SELECT item_event_type::int AS \"Value\" FROM item_events WHERE item_event_type <> 1"));
        Assert.Equal([2, 2, 1, 7], await Ints(context, "SELECT e.article_item_event_type::int AS \"Value\" FROM article_item_events AS e INNER JOIN events AS b ON b.guid = e.guid ORDER BY b.occurred_at, e.item_guid = '" + tool.Guid + "' DESC"));

        await migrator.MigrateAsync();

        var history = await context.ItemEvents.AsNoTracking().OrderBy(e => e.OccurredAt).ToListAsync();
        Assert.Equal([ItemEventType.Created, ItemEventType.Moved, ItemEventType.Expired], history.Select(e => e.ItemEventType));
        Assert.All(history, e => Assert.Equal(tool.Guid, e.ItemGuid));
        Assert.Equal(shelf.Guid, history[1].ToItemContainerGuid);
        Assert.Null(history[1].FromItemContainerGuid);
        Assert.Equal(actor, history[0].ActorGuid);

        Assert.Equal(
            3,
            (await Ints(context, "SELECT COUNT(*)::int AS \"Value\" FROM events WHERE event_type = 6 AND guid IN (SELECT guid FROM item_events)")).Single());

        Assert.Equal(
            [ArticleItemEventType.Moved, ArticleItemEventType.Added, ArticleItemEventType.Added],
            (await context.ArticleItemEvents.AsNoTracking().Select(e => e.ArticleItemEventType).ToListAsync()).Order());
    }

    private static Task<List<int>> Ints(Fargo.Infrastructure.Persistence.FargoDbContext context, string sql)
        => context.Database.SqlQueryRaw<int>(sql).ToListAsync();
}
