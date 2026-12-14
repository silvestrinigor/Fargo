using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Migrations;

/// <summary>
/// Data and trigger steps of the split of stock events out of <c>item_events</c> into their own <c>stock_events</c>
/// table.
/// </summary>
internal static class SplitStockEventsMigrationExtensions
{
    // ItemEventType 12..20 map to StockEventType 1..9, so the new type is the old one minus 11.
    private const int ItemToStockTypeOffset = 11;

    // EventType.Container and EventType.Stock, append-only so the values are stable.
    private const int ContainerEventType = 6;

    private const int StockEventType = 7;

    // SettingKey.EventRetention, EventType.Container and EventType.Stock as a retention scope.
    private const int EventRetentionKey = 1;

    private const int ContainerScope = 6;

    private const int StockScope = 7;

    /// <summary>
    /// Moves every stock row of <c>item_events</c> (one with a stock effect) into <c>stock_events</c>, keeping the same
    /// guid and the same base <c>events</c> row, which becomes <see cref="Core.Events.EventType.Stock"/>.
    /// </summary>
    public static void MoveStockEventsToStockEvents(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"""
            INSERT INTO stock_events (guid, container_guid, article_guid, stock_event_type, quantity, stock_effect, correlation_guid)
            SELECT guid, item_guid, article_guid, (item_event_type - {ItemToStockTypeOffset})::smallint, quantity, stock_effect, correlation_guid
            FROM item_events
            WHERE stock_effect IS NOT NULL;
            """);

        migrationBuilder.Sql(
            $"""
            UPDATE events SET event_type = {StockEventType}
            WHERE guid IN (SELECT guid FROM item_events WHERE stock_effect IS NOT NULL);
            """);

        // Deleting an item_events row fires the base-row trigger, which would delete the shared events row and cascade
        // to the new stock_events row. Disable it for this delete: the base rows belong to the stock events now.
        migrationBuilder.Sql("ALTER TABLE item_events DISABLE TRIGGER tr_item_events_delete_base_row;");

        migrationBuilder.Sql("DELETE FROM item_events WHERE stock_effect IS NOT NULL;");

        migrationBuilder.Sql("ALTER TABLE item_events ENABLE TRIGGER tr_item_events_delete_base_row;");
    }

    /// <summary>
    /// Moves the stock metrics trigger from <c>item_events</c> to <c>stock_events</c>, adds the base-row delete trigger
    /// to <c>stock_events</c>, and points the article mass and volume functions at <c>stock_events</c>.
    /// </summary>
    public static void MoveStockTriggersToStockEvents(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        // The old mark trigger read item_events.stock_effect, a column this migration drops.
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS tr_item_events_mark_stock_containers ON item_events;");

        migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_item_container_metrics_mark_stock_events();");

        migrationBuilder.Sql(
            """
            CREATE FUNCTION fn_stock_events_mark_containers() RETURNS trigger AS $$
            DECLARE
                changed record;
            BEGIN
                IF TG_OP = 'DELETE' THEN
                    changed := OLD;
                ELSE
                    changed := NEW;
                END IF;

                INSERT INTO item_container_metrics_dirty (container_guid)
                VALUES (changed.container_guid)
                ON CONFLICT DO NOTHING;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            """
            CREATE TRIGGER tr_stock_events_mark_containers
            AFTER INSERT OR DELETE ON stock_events
            FOR EACH ROW EXECUTE FUNCTION fn_stock_events_mark_containers();
            """);

        migrationBuilder.CreateEventBaseRowTrigger("stock_events");

        PointArticleMetricsFunctionsAtStockEvents(migrationBuilder);
    }

    public static void MoveStockTriggersBackToItemEvents(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.DropEventBaseRowTrigger("stock_events");

        migrationBuilder.Sql("DROP TRIGGER IF EXISTS tr_stock_events_mark_containers ON stock_events;");

        migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_stock_events_mark_containers();");

        migrationBuilder.Sql(
            """
            CREATE FUNCTION fn_item_container_metrics_mark_stock_events() RETURNS trigger AS $$
            DECLARE
                changed record;
            BEGIN
                IF TG_OP = 'DELETE' THEN
                    changed := OLD;
                ELSE
                    changed := NEW;
                END IF;

                IF changed.stock_effect IS NOT NULL THEN
                    INSERT INTO item_container_metrics_dirty (container_guid)
                    VALUES (changed.item_guid)
                    ON CONFLICT DO NOTHING;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            """
            CREATE TRIGGER tr_item_events_mark_stock_containers
            AFTER INSERT OR DELETE ON item_events
            FOR EACH ROW EXECUTE FUNCTION fn_item_container_metrics_mark_stock_events();
            """);

        PointArticleMetricsFunctionsAtItemEvents(migrationBuilder);
    }

    /// <summary>
    /// Moves every stock row back from <c>stock_events</c> into <c>item_events</c>, mapping the type back and marking
    /// the base <c>events</c> rows as container events again.
    /// </summary>
    public static void MoveStockEventsBackToItemEvents(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"""
            INSERT INTO item_events (guid, item_guid, item_event_type, article_guid, quantity, stock_effect, correlation_guid)
            SELECT guid, container_guid, (stock_event_type + {ItemToStockTypeOffset})::smallint, article_guid, quantity, stock_effect, correlation_guid
            FROM stock_events;
            """);

        migrationBuilder.Sql(
            $"""
            UPDATE events SET event_type = {ContainerEventType}
            WHERE guid IN (SELECT guid FROM stock_events);
            """);
    }

    /// <summary>
    /// Copies each <see cref="Core.Events.EventType.Container"/>-scoped event retention to a
    /// <see cref="Core.Events.EventType.Stock"/>-scoped one, so stock retention behaves as it did before the split.
    /// </summary>
    public static void CopyContainerRetentionToStock(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"""
            INSERT INTO settings (guid, key, scope, value, updated_at, updated_by_actor_guid)
            SELECT gen_random_uuid(), key, {StockScope}, value, updated_at, updated_by_actor_guid
            FROM settings
            WHERE key = {EventRetentionKey}
              AND scope = {ContainerScope}
              AND NOT EXISTS (SELECT 1 FROM settings existing WHERE existing.key = {EventRetentionKey} AND existing.scope = {StockScope});
            """);
    }

    public static void RemoveStockScopedRetention(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"DELETE FROM settings WHERE key = {EventRetentionKey} AND scope = {StockScope};");
    }

    private static void PointArticleMetricsFunctionsAtStockEvents(MigrationBuilder migrationBuilder)
        => ReplaceArticleMetricsFunctions(
            migrationBuilder,
            "SELECT DISTINCT container_guid FROM stock_events WHERE article_guid = {0}");

    private static void PointArticleMetricsFunctionsAtItemEvents(MigrationBuilder migrationBuilder)
        => ReplaceArticleMetricsFunctions(
            migrationBuilder,
            "SELECT DISTINCT item_guid FROM item_events WHERE article_guid = {0} AND stock_effect IS NOT NULL");

    // The containers that hold an article as event-tracked stock, with {0} the article guid of the changed row.
    private static void ReplaceArticleMetricsFunctions(MigrationBuilder migrationBuilder, string stockContainersQuery)
    {
        migrationBuilder.Sql(
            $"""
            CREATE OR REPLACE FUNCTION fn_item_container_metrics_mark_articles() RETURNS trigger AS $$
            BEGIN
                IF OLD.mass_in_grams IS DISTINCT FROM NEW.mass_in_grams THEN
                    INSERT INTO item_container_metrics_dirty (container_guid)
                    SELECT DISTINCT parent_item_container_guid FROM items
                    WHERE article_guid = NEW.guid AND parent_item_container_guid IS NOT NULL
                    ON CONFLICT DO NOTHING;

                    INSERT INTO item_container_metrics_dirty (container_guid)
                    {string.Format(System.Globalization.CultureInfo.InvariantCulture, stockContainersQuery, "NEW.guid")}
                    ON CONFLICT DO NOTHING;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE OR REPLACE FUNCTION fn_item_container_metrics_mark_volume() RETURNS trigger AS $$
            BEGIN
                IF OLD.x_in_millimeters IS DISTINCT FROM NEW.x_in_millimeters
                    OR OLD.y_in_millimeters IS DISTINCT FROM NEW.y_in_millimeters
                    OR OLD.z_in_millimeters IS DISTINCT FROM NEW.z_in_millimeters THEN
                    INSERT INTO item_container_metrics_dirty (container_guid)
                    SELECT DISTINCT parent_item_container_guid FROM items
                    WHERE article_guid = NEW.article_guid AND parent_item_container_guid IS NOT NULL
                    ON CONFLICT DO NOTHING;

                    INSERT INTO item_container_metrics_dirty (container_guid)
                    {string.Format(System.Globalization.CultureInfo.InvariantCulture, stockContainersQuery, "NEW.article_guid")}
                    ON CONFLICT DO NOTHING;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);
    }
}
