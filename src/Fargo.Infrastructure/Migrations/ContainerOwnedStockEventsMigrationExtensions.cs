using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Migrations;

/// <summary>
/// Data steps of the move of event-tracked stock from <c>article_item_events</c> to container-owned <c>item_events</c>.
/// </summary>
internal static class ContainerOwnedStockEventsMigrationExtensions
{
    /// <summary>
    /// Audit logs of the removed single stock command become Legacy, so its reference row can be deleted.
    /// </summary>
    public static void MoveRemovedStockAuditLogsToLegacy(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql("UPDATE audit_logs SET audit_log_type = 99 WHERE audit_log_type = 206;");
    }

    /// <summary>
    /// Copies the stock events of event-tracked articles into <c>item_events</c>, owned by their container, and deletes
    /// them from <c>article_item_events</c>.
    /// </summary>
    /// <remarks>
    /// A move becomes two events, one per container, correlated by the guid of the original event. A side whose
    /// container no longer exists is dropped, as are legacy events with no container: neither counts in today's stock.
    /// The stock events of entity items stay in <c>article_item_events</c>; they count nothing.
    /// </remarks>
    public static void MoveEventTrackedStockToItemEvents(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        // Old types: 1 Moved, 2 Added, 3 Removed, 4 OpeningBalance, 5 Lost, 6 Found, 8 Consumed, 9 Produced.
        // New types: 12 StockAdded, 13 StockRemoved, 14 StockMovedTo, 15 StockMovedFrom, 16 StockLost, 17 StockFound,
        // 18 StockConsumed, 19 StockProduced, 20 StockOpeningBalance. Effects: 1 Increase, 2 Decrease.
        migrationBuilder.Sql(
            """
            CREATE TEMPORARY TABLE stock_backfill ON COMMIT DROP AS
            WITH old AS
            (
                SELECT
                    moviment.guid,
                    moviment.article_guid,
                    moviment.article_item_event_type AS kind,
                    moviment.quantity,
                    moviment.from_item_container_guid AS from_guid,
                    moviment.to_item_container_guid AS to_guid,
                    event.occurred_at,
                    event.actor_guid
                FROM article_item_events AS moviment
                INNER JOIN events AS event
                    ON event.guid = moviment.guid
                WHERE moviment.item_guid IS NULL
            ),
            sides AS
            (
                -- The decrease side of every event that has an origin.
                SELECT
                    old.*,
                    old.from_guid AS owner_guid,
                    2::smallint AS effect,
                    CASE old.kind
                        WHEN 1 THEN 14
                        WHEN 3 THEN 13
                        WHEN 4 THEN 20
                        WHEN 5 THEN 16
                        WHEN 8 THEN 18
                    END::smallint AS item_event_type
                FROM old
                WHERE old.from_guid IS NOT NULL
                  AND old.kind IN (1, 3, 4, 5, 8)

                UNION ALL

                -- The increase side of every event that has a destination.
                SELECT
                    old.*,
                    old.to_guid AS owner_guid,
                    1::smallint AS effect,
                    CASE old.kind
                        WHEN 1 THEN 15
                        WHEN 2 THEN 12
                        WHEN 4 THEN 20
                        WHEN 6 THEN 17
                        WHEN 9 THEN 19
                    END::smallint AS item_event_type
                FROM old
                WHERE old.to_guid IS NOT NULL
                  AND old.kind IN (1, 2, 4, 6, 9)
            )
            SELECT
                gen_random_uuid() AS guid,
                sides.owner_guid,
                sides.article_guid,
                sides.item_event_type,
                sides.effect,
                sides.quantity,
                CASE WHEN sides.kind = 1 THEN sides.guid END AS correlation_guid,
                sides.occurred_at,
                sides.actor_guid
            FROM sides
            WHERE EXISTS (SELECT 1 FROM items WHERE items.guid = sides.owner_guid);
            """);

        migrationBuilder.Sql(
            """
            INSERT INTO events (guid, event_type, occurred_at, actor_guid)
            SELECT guid, 6, occurred_at, actor_guid FROM stock_backfill;
            """);

        migrationBuilder.Sql(
            """
            INSERT INTO item_events (guid, item_guid, item_event_type, article_guid, quantity, stock_effect, correlation_guid)
            SELECT guid, owner_guid, item_event_type, article_guid, quantity, effect, correlation_guid FROM stock_backfill;
            """);

        // Deleting the base rows cascades to article_item_events.
        migrationBuilder.Sql(
            """
            DELETE FROM events
            WHERE guid IN (SELECT guid FROM article_item_events WHERE item_guid IS NULL);
            """);
    }

    /// <summary>
    /// Deletes the stock events from <c>item_events</c> before their columns are dropped. The stock history is not
    /// moved back.
    /// </summary>
    public static void DeleteContainerOwnedStockEvents(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            """
            DELETE FROM events
            WHERE guid IN (SELECT guid FROM item_events WHERE stock_effect IS NOT NULL);
            """);
    }

    /// <summary>
    /// Marks the container of a stock event for recalculation when the event is added or deleted, and points the
    /// mass and volume triggers of articles at the stock events, so a new unit mass or volume marks every container
    /// that holds the article.
    /// </summary>
    /// <remarks>
    /// The old marking trigger moved with the table to <c>article_item_events</c>, where it only fires for
    /// event-tracked rows, which this migration removes.
    /// </remarks>
    public static void CreateStockEventMetricsTriggers(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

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

        ReplaceArticleMetricsFunctions(
            migrationBuilder,
            "SELECT DISTINCT item_guid FROM item_events WHERE article_guid = {0} AND stock_effect IS NOT NULL");
    }

    public static void DropStockEventMetricsTriggers(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql("DROP TRIGGER IF EXISTS tr_item_events_mark_stock_containers ON item_events;");

        migrationBuilder.Sql("DROP FUNCTION IF EXISTS fn_item_container_metrics_mark_stock_events();");

        ReplaceArticleMetricsFunctions(
            migrationBuilder,
            "SELECT DISTINCT to_item_container_guid FROM article_item_events WHERE article_guid = {0} AND item_guid IS NULL AND to_item_container_guid IS NOT NULL");
    }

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
