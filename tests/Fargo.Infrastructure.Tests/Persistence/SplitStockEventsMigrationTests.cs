using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The split of stock events out of <c>item_events</c> into <c>stock_events</c> copies the data by hand, so a stock
/// row present before the migration is checked to land in <c>stock_events</c> with the same guid, the same base event
/// row (now <see cref="Core.Events.EventType.Stock"/>) and the mapped type, while a plain item event stays put.
/// </summary>
public sealed class SplitStockEventsMigrationTests : IAsyncLifetime
{
    private const string BeforeMigration = "20261214181937_DropArticleItemEvents";

    private const string SplitMigration = "20261214203615_SplitStockEvents";

    private static readonly Guid SandArticle = Guid.Parse("7a1c0000-0000-4000-8000-00000000000c");
    private static readonly Guid WidgetArticle = Guid.Parse("7a1c0000-0000-4000-8000-00000000000a");
    private static readonly Guid SiloArticle = Guid.Parse("7a1c0000-0000-4000-8000-00000000000b");
    private static readonly Guid Silo = Guid.Parse("7a1c0000-0000-4000-8000-000000000001");
    private static readonly Guid Widget = Guid.Parse("7a1c0000-0000-4000-8000-000000000002");
    private static readonly Guid StockEventGuid = Guid.Parse("7a1c0000-0000-4000-8000-0000000000e1");
    private static readonly Guid CreatedEventGuid = Guid.Parse("7a1c0000-0000-4000-8000-0000000000e2");
    private static readonly Guid Correlation = Guid.Parse("7a1c0000-0000-4000-8000-0000000000c1");

    private readonly PostgresFixture postgres = new();

    public Task InitializeAsync() => postgres.StartWithoutMigratingAsync();

    public Task DisposeAsync() => postgres.DisposeAsync();

    [Fact]
    public async Task Migration_ShouldMoveEveryStockRowToStockEventsKeepingItsGuidAndMappingItsType()
    {
        await using var context = postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync(BeforeMigration);

        // StockAdded is ItemEventType 12 and maps to StockEventType 1; the control Created event (3) must stay put.
        // The interpolated values are this test's own GUID constants.
#pragma warning disable EF1002
        await context.Database.ExecuteSqlRawAsync(
            $"""
            INSERT INTO entities (guid, entity_type)
            VALUES ('{SandArticle}', 0), ('{WidgetArticle}', 0), ('{SiloArticle}', 0),
                   ('{Silo}', 1), ('{Widget}', 1);

            INSERT INTO articles (guid, name, description, article_type, tracking_mode, is_active)
            VALUES ('{SandArticle}', 'Sand', '', 1, 2, true),
                   ('{WidgetArticle}', 'Widget', '', 1, 1, true),
                   ('{SiloArticle}', 'Silo', '', 5, 1, true);

            INSERT INTO items (guid, article_guid, parent_item_container_guid, is_fixed, status)
            VALUES ('{Silo}', '{SiloArticle}', NULL, false, 1),
                   ('{Widget}', '{WidgetArticle}', '{Silo}', false, 1);

            INSERT INTO events (guid, event_type, occurred_at)
            VALUES ('{StockEventGuid}', 6, '2026-01-01T10:00:00Z'),
                   ('{CreatedEventGuid}', 6, '2026-01-02T10:00:00Z');

            INSERT INTO item_events (guid, item_guid, item_event_type, article_guid, quantity, stock_effect, correlation_guid)
            VALUES ('{StockEventGuid}', '{Silo}', 12, '{SandArticle}', 100, 1, '{Correlation}');

            INSERT INTO item_events (guid, item_guid, item_event_type)
            VALUES ('{CreatedEventGuid}', '{Widget}', 3);
            """);
#pragma warning restore EF1002

        await migrator.MigrateAsync(SplitMigration);

        // The stock row moved to stock_events with the same guid, its owner container, and the mapped type.
        var stock = await context.Database
            .SqlQuery<StockRow>(
                $"""
                SELECT guid, container_guid AS container, article_guid AS article,
                       stock_event_type::integer AS type, quantity, stock_effect::integer AS effect, correlation_guid AS correlation
                FROM stock_events
                WHERE guid = {StockEventGuid}
                """)
            .SingleAsync();

        Assert.Equal(new StockRow(StockEventGuid, Silo, SandArticle, 1, 100d, 1, Correlation), stock);

        // Its base event row is now EventType.Stock (7).
        Assert.Equal(7, await ScalarAsync(context, $"SELECT event_type AS \"Value\" FROM events WHERE guid = '{StockEventGuid}'"));

        // The stock row left item_events; the plain Created event stayed, still a container event.
        Assert.Equal(0, await ScalarAsync(context, $"SELECT count(*)::integer AS \"Value\" FROM item_events WHERE guid = '{StockEventGuid}'"));
        Assert.Equal(1, await ScalarAsync(context, $"SELECT count(*)::integer AS \"Value\" FROM item_events WHERE guid = '{CreatedEventGuid}' AND item_event_type = 3"));
        Assert.Equal(6, await ScalarAsync(context, $"SELECT event_type AS \"Value\" FROM events WHERE guid = '{CreatedEventGuid}'"));
        Assert.Equal(0, await ScalarAsync(context, "SELECT count(*)::integer AS \"Value\" FROM stock_events WHERE guid <> '" + StockEventGuid + "'"));
    }

    private static async Task<int> ScalarAsync(DbContext context, string sql)
#pragma warning disable EF1002
        => await context.Database.SqlQueryRaw<int>(sql).SingleAsync();
#pragma warning restore EF1002

    private sealed record StockRow(Guid Guid, Guid Container, Guid Article, int Type, double Quantity, int Effect, Guid? Correlation);
}
