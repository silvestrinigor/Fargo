using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Migrations;

/// <summary>
/// Migration helpers for the triggers that mark a container in <c>item_container_metrics_dirty</c> when what is
/// directly inside it changes.
/// </summary>
/// <remarks>
/// <para>
/// Triggers rather than a save-changes interceptor, because they also see changes the context never tracks: the items
/// a database cascade deletes with their container, the events deleted by retention or with their article, and raw SQL.
/// A mark is written in the transaction of the change, so a change and its mark commit or roll back together.
/// </para>
/// <para>
/// A mark is an <c>INSERT ... ON CONFLICT DO NOTHING</c> on the container key. Two open transactions that change the
/// same container wait for each other on that insert until the first commits.
/// </para>
/// </remarks>
internal static class ContainerMetricsTriggerMigrationExtensions
{
    private const string MarkTable = "item_container_metrics_dirty";

    // ArticleType.Container. Enum members are append-only, so the value is stable.
    private const int ContainerArticleType = 5;

    private const string ItemsFunction = "fn_item_container_metrics_mark_items";
    private const string ItemsTrigger = "tr_item_container_metrics_mark_items";
    private const string ItemEventsFunction = "fn_item_container_metrics_mark_item_events";
    private const string ItemEventsTrigger = "tr_item_container_metrics_mark_item_events";
    private const string ArticlesFunction = "fn_item_container_metrics_mark_articles";
    private const string ArticlesTrigger = "tr_item_container_metrics_mark_articles";
    private const string MaxMassFunction = "fn_item_container_metrics_mark_max_mass";
    private const string MaxMassTrigger = "tr_item_container_metrics_mark_max_mass";
    private const string FootprintFunction = "fn_item_container_metrics_mark_footprint";
    private const string FootprintTrigger = "tr_item_container_metrics_mark_footprint";
    private const string VolumeFunction = "fn_item_container_metrics_mark_volume";
    private const string VolumeTrigger = "tr_item_container_metrics_mark_volume";

    public static void CreateContainerMetricsTriggers(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        // Items: the parent of an item that is added, removed or moved (both parents of a move). A new container item
        // also marks itself, so it gets its first figure.
        migrationBuilder.Sql(
            $"""
            CREATE FUNCTION {ItemsFunction}() RETURNS trigger AS $$
            BEGIN
                IF TG_OP = 'INSERT' THEN
                    IF NEW.parent_item_container_guid IS NOT NULL THEN
                        INSERT INTO {MarkTable} (container_guid) VALUES (NEW.parent_item_container_guid)
                        ON CONFLICT DO NOTHING;
                    END IF;

                    INSERT INTO {MarkTable} (container_guid)
                    SELECT NEW.guid FROM articles WHERE guid = NEW.article_guid AND article_type = {ContainerArticleType}
                    ON CONFLICT DO NOTHING;
                ELSIF TG_OP = 'DELETE' THEN
                    IF OLD.parent_item_container_guid IS NOT NULL THEN
                        INSERT INTO {MarkTable} (container_guid) VALUES (OLD.parent_item_container_guid)
                        ON CONFLICT DO NOTHING;
                    END IF;
                ELSE
                    IF OLD.parent_item_container_guid IS DISTINCT FROM NEW.parent_item_container_guid THEN
                        INSERT INTO {MarkTable} (container_guid)
                        SELECT guid FROM (VALUES (OLD.parent_item_container_guid), (NEW.parent_item_container_guid)) AS parents(guid)
                        WHERE guid IS NOT NULL
                        ON CONFLICT DO NOTHING;
                    END IF;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {ItemsTrigger}
            AFTER INSERT OR DELETE OR UPDATE OF parent_item_container_guid ON items
            FOR EACH ROW EXECUTE FUNCTION {ItemsFunction}();
            """);

        // Item events: the stock an event adds or removes, for event-tracked stock only (an event of an entity-tracked
        // item records a move that the items trigger already marks). Deleting an event changes the stock too.
        migrationBuilder.Sql(
            $"""
            CREATE FUNCTION {ItemEventsFunction}() RETURNS trigger AS $$
            DECLARE
                changed record;
            BEGIN
                IF TG_OP = 'DELETE' THEN
                    changed := OLD;
                ELSE
                    changed := NEW;
                END IF;

                IF changed.item_guid IS NULL THEN
                    INSERT INTO {MarkTable} (container_guid)
                    SELECT guid FROM (VALUES (changed.to_item_container_guid), (changed.from_item_container_guid)) AS containers(guid)
                    WHERE guid IS NOT NULL
                    ON CONFLICT DO NOTHING;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {ItemEventsTrigger}
            AFTER INSERT OR DELETE ON item_events
            FOR EACH ROW EXECUTE FUNCTION {ItemEventsFunction}();
            """);

        // Articles: a new mass changes every container that holds the article, as items or as event stock.
        migrationBuilder.Sql(
            $"""
            CREATE FUNCTION {ArticlesFunction}() RETURNS trigger AS $$
            BEGIN
                IF OLD.mass_in_grams IS DISTINCT FROM NEW.mass_in_grams THEN
                    INSERT INTO {MarkTable} (container_guid)
                    SELECT DISTINCT parent_item_container_guid FROM items
                    WHERE article_guid = NEW.guid AND parent_item_container_guid IS NOT NULL
                    ON CONFLICT DO NOTHING;

                    INSERT INTO {MarkTable} (container_guid)
                    SELECT DISTINCT to_item_container_guid FROM item_events
                    WHERE article_guid = NEW.guid AND item_guid IS NULL AND to_item_container_guid IS NOT NULL
                    ON CONFLICT DO NOTHING;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {ArticlesTrigger}
            AFTER UPDATE OF mass_value, mass_unit ON articles
            FOR EACH ROW EXECUTE FUNCTION {ArticlesFunction}();
            """);
    }

    /// <summary>
    /// Marks the containers of an article when its maximum mass changes, so their capacity band is checked again.
    /// </summary>
    public static void CreateContainerMaxMassTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"""
            CREATE FUNCTION {MaxMassFunction}() RETURNS trigger AS $$
            BEGIN
                IF OLD.max_mass_in_grams IS DISTINCT FROM NEW.max_mass_in_grams THEN
                    INSERT INTO {MarkTable} (container_guid)
                    SELECT guid FROM items WHERE article_guid = NEW.article_guid
                    ON CONFLICT DO NOTHING;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {MaxMassTrigger}
            AFTER UPDATE OF max_mass_value, max_mass_unit ON article_containers
            FOR EACH ROW EXECUTE FUNCTION {MaxMassFunction}();
            """);
    }

    public static void DropContainerMaxMassTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {MaxMassTrigger} ON article_containers;");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {MaxMassFunction}();");
    }

    /// <summary>
    /// Marks the containers that hold an article when its footprint changes, so the floor space inside them is
    /// calculated again.
    /// </summary>
    public static void CreateArticleFootprintTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"""
            CREATE FUNCTION {FootprintFunction}() RETURNS trigger AS $$
            BEGIN
                IF OLD.x_in_millimeters IS DISTINCT FROM NEW.x_in_millimeters
                    OR OLD.y_in_millimeters IS DISTINCT FROM NEW.y_in_millimeters THEN
                    INSERT INTO {MarkTable} (container_guid)
                    SELECT DISTINCT parent_item_container_guid FROM items
                    WHERE article_guid = NEW.article_guid AND parent_item_container_guid IS NOT NULL
                    ON CONFLICT DO NOTHING;

                    INSERT INTO {MarkTable} (container_guid)
                    SELECT DISTINCT to_item_container_guid FROM item_events
                    WHERE article_guid = NEW.article_guid AND item_guid IS NULL AND to_item_container_guid IS NOT NULL
                    ON CONFLICT DO NOTHING;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {FootprintTrigger}
            AFTER UPDATE OF x_value, x_unit, y_value, y_unit ON article_dimensions
            FOR EACH ROW EXECUTE FUNCTION {FootprintFunction}();
            """);
    }

    public static void DropArticleFootprintTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {FootprintTrigger} ON article_dimensions;");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {FootprintFunction}();");
    }

    /// <summary>
    /// Marks the containers that hold an article when its volume changes, so the volume inside them is calculated
    /// again.
    /// </summary>
    public static void CreateArticleVolumeTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"""
            CREATE FUNCTION {VolumeFunction}() RETURNS trigger AS $$
            BEGIN
                IF OLD.x_in_millimeters IS DISTINCT FROM NEW.x_in_millimeters
                    OR OLD.y_in_millimeters IS DISTINCT FROM NEW.y_in_millimeters
                    OR OLD.z_in_millimeters IS DISTINCT FROM NEW.z_in_millimeters THEN
                    INSERT INTO {MarkTable} (container_guid)
                    SELECT DISTINCT parent_item_container_guid FROM items
                    WHERE article_guid = NEW.article_guid AND parent_item_container_guid IS NOT NULL
                    ON CONFLICT DO NOTHING;

                    INSERT INTO {MarkTable} (container_guid)
                    SELECT DISTINCT to_item_container_guid FROM item_events
                    WHERE article_guid = NEW.article_guid AND item_guid IS NULL AND to_item_container_guid IS NOT NULL
                    ON CONFLICT DO NOTHING;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {VolumeTrigger}
            AFTER UPDATE OF x_value, x_unit, y_value, y_unit, z_value, z_unit ON article_dimensions
            FOR EACH ROW EXECUTE FUNCTION {VolumeFunction}();
            """);
    }

    public static void DropArticleVolumeTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {VolumeTrigger} ON article_dimensions;");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {VolumeFunction}();");
    }
    public static void DropContainerMetricsTriggers(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {ArticlesTrigger} ON articles;");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {ArticlesFunction}();");
        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {ItemEventsTrigger} ON item_events;");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {ItemEventsFunction}();");
        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {ItemsTrigger} ON items;");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {ItemsFunction}();");
    }
}
