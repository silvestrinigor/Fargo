using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <summary>
    /// A lost item keeps its container, so losing or finding an item changes only its status. The containment history
    /// now records the item's status in each period, and the history and container-metrics triggers fire on a status
    /// change as well as a container change, so point-in-time counts and container mass and volume stay correct.
    /// </summary>
    /// <inheritdoc />
    public partial class LostItemsStayInContainer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A lost item keeps its container; where it was lost is read from its Lost event, not a column.
            migrationBuilder.DropColumn(
                name: "lost_from_container_guid",
                table: "items");

            // Each containment-history period now records the item's status at the time. Existing rows are active.
            migrationBuilder.Sql(
                "ALTER TABLE item_parent_container_history ADD COLUMN status smallint NOT NULL DEFAULT 1;");

            // History trigger: open a new period when the container OR the status changes.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_item_parent_container_history()
                RETURNS TRIGGER
                LANGUAGE plpgsql
                AS $$
                DECLARE
                    change_instant timestamptz := clock_timestamp();
                BEGIN
                    IF (TG_OP = 'INSERT') THEN
                        INSERT INTO item_parent_container_history
                            (item_guid, parent_item_container_guid, removed_from_containers, status, valid_period)
                        VALUES
                            (NEW.guid,
                             NEW.parent_item_container_guid,
                             NEW.parent_item_container_guid IS NULL,
                             NEW.status,
                             tstzrange(change_instant, 'infinity', '[)'));

                        RETURN NEW;
                    END IF;

                    IF (TG_OP = 'UPDATE') THEN
                        IF (NEW.parent_item_container_guid IS DISTINCT FROM OLD.parent_item_container_guid
                            OR NEW.status IS DISTINCT FROM OLD.status) THEN
                            UPDATE item_parent_container_history
                            SET valid_period = tstzrange(lower(valid_period), change_instant, '[)')
                            WHERE item_guid = NEW.guid
                              AND upper(valid_period) = 'infinity';

                            INSERT INTO item_parent_container_history
                                (item_guid, parent_item_container_guid, removed_from_containers, status, valid_period)
                            VALUES
                                (NEW.guid,
                                 NEW.parent_item_container_guid,
                                 NEW.parent_item_container_guid IS NULL,
                                 NEW.status,
                                 tstzrange(change_instant, 'infinity', '[)'));
                        END IF;

                        RETURN NEW;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            migrationBuilder.Sql("DROP TRIGGER IF EXISTS tr_item_parent_container_history ON items;");
            migrationBuilder.Sql(
                """
                CREATE TRIGGER tr_item_parent_container_history
                AFTER INSERT OR UPDATE OF parent_item_container_guid, status ON items
                FOR EACH ROW
                EXECUTE FUNCTION fn_item_parent_container_history();
                """);

            // Container-metrics trigger: a status change alters a container's active mass and volume, so mark the
            // container for recalculation on a status change too.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_item_container_metrics_mark_items() RETURNS trigger AS $$
                BEGIN
                    IF TG_OP = 'INSERT' THEN
                        IF NEW.parent_item_container_guid IS NOT NULL THEN
                            INSERT INTO item_container_metrics_dirty (container_guid) VALUES (NEW.parent_item_container_guid)
                            ON CONFLICT DO NOTHING;
                        END IF;

                        INSERT INTO item_container_metrics_dirty (container_guid)
                        SELECT NEW.guid FROM articles WHERE guid = NEW.article_guid AND article_type = 5
                        ON CONFLICT DO NOTHING;
                    ELSIF TG_OP = 'DELETE' THEN
                        IF OLD.parent_item_container_guid IS NOT NULL THEN
                            INSERT INTO item_container_metrics_dirty (container_guid) VALUES (OLD.parent_item_container_guid)
                            ON CONFLICT DO NOTHING;
                        END IF;
                    ELSE
                        IF OLD.parent_item_container_guid IS DISTINCT FROM NEW.parent_item_container_guid THEN
                            INSERT INTO item_container_metrics_dirty (container_guid)
                            SELECT guid FROM (VALUES (OLD.parent_item_container_guid), (NEW.parent_item_container_guid)) AS parents(guid)
                            WHERE guid IS NOT NULL
                            ON CONFLICT DO NOTHING;
                        ELSIF OLD.status IS DISTINCT FROM NEW.status AND NEW.parent_item_container_guid IS NOT NULL THEN
                            INSERT INTO item_container_metrics_dirty (container_guid) VALUES (NEW.parent_item_container_guid)
                            ON CONFLICT DO NOTHING;
                        END IF;
                    END IF;

                    RETURN NULL;
                END;
                $$ LANGUAGE plpgsql;
                """);

            migrationBuilder.Sql("DROP TRIGGER IF EXISTS tr_item_container_metrics_mark_items ON items;");
            migrationBuilder.Sql(
                """
                CREATE TRIGGER tr_item_container_metrics_mark_items
                AFTER INSERT OR DELETE OR UPDATE OF parent_item_container_guid, status ON items
                FOR EACH ROW EXECUTE FUNCTION fn_item_container_metrics_mark_items();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Restore the container-metrics trigger that fires only on a container change.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_item_container_metrics_mark_items() RETURNS trigger AS $$
                BEGIN
                    IF TG_OP = 'INSERT' THEN
                        IF NEW.parent_item_container_guid IS NOT NULL THEN
                            INSERT INTO item_container_metrics_dirty (container_guid) VALUES (NEW.parent_item_container_guid)
                            ON CONFLICT DO NOTHING;
                        END IF;

                        INSERT INTO item_container_metrics_dirty (container_guid)
                        SELECT NEW.guid FROM articles WHERE guid = NEW.article_guid AND article_type = 5
                        ON CONFLICT DO NOTHING;
                    ELSIF TG_OP = 'DELETE' THEN
                        IF OLD.parent_item_container_guid IS NOT NULL THEN
                            INSERT INTO item_container_metrics_dirty (container_guid) VALUES (OLD.parent_item_container_guid)
                            ON CONFLICT DO NOTHING;
                        END IF;
                    ELSE
                        IF OLD.parent_item_container_guid IS DISTINCT FROM NEW.parent_item_container_guid THEN
                            INSERT INTO item_container_metrics_dirty (container_guid)
                            SELECT guid FROM (VALUES (OLD.parent_item_container_guid), (NEW.parent_item_container_guid)) AS parents(guid)
                            WHERE guid IS NOT NULL
                            ON CONFLICT DO NOTHING;
                        END IF;
                    END IF;

                    RETURN NULL;
                END;
                $$ LANGUAGE plpgsql;
                """);

            migrationBuilder.Sql("DROP TRIGGER IF EXISTS tr_item_container_metrics_mark_items ON items;");
            migrationBuilder.Sql(
                """
                CREATE TRIGGER tr_item_container_metrics_mark_items
                AFTER INSERT OR DELETE OR UPDATE OF parent_item_container_guid ON items
                FOR EACH ROW EXECUTE FUNCTION fn_item_container_metrics_mark_items();
                """);

            // Restore the history trigger that reacts only to a container change.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_item_parent_container_history()
                RETURNS TRIGGER
                LANGUAGE plpgsql
                AS $$
                DECLARE
                    change_instant timestamptz := clock_timestamp();
                BEGIN
                    IF (TG_OP = 'INSERT') THEN
                        INSERT INTO item_parent_container_history
                            (item_guid, parent_item_container_guid, removed_from_containers, valid_period)
                        VALUES
                            (NEW.guid,
                             NEW.parent_item_container_guid,
                             NEW.parent_item_container_guid IS NULL,
                             tstzrange(change_instant, 'infinity', '[)'));

                        RETURN NEW;
                    END IF;

                    IF (TG_OP = 'UPDATE') THEN
                        IF (NEW.parent_item_container_guid IS DISTINCT FROM OLD.parent_item_container_guid) THEN
                            UPDATE item_parent_container_history
                            SET valid_period = tstzrange(lower(valid_period), change_instant, '[)')
                            WHERE item_guid = NEW.guid
                              AND upper(valid_period) = 'infinity';

                            INSERT INTO item_parent_container_history
                                (item_guid, parent_item_container_guid, removed_from_containers, valid_period)
                            VALUES
                                (NEW.guid,
                                 NEW.parent_item_container_guid,
                                 NEW.parent_item_container_guid IS NULL,
                                 tstzrange(change_instant, 'infinity', '[)'));
                        END IF;

                        RETURN NEW;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            migrationBuilder.Sql("DROP TRIGGER IF EXISTS tr_item_parent_container_history ON items;");
            migrationBuilder.Sql(
                """
                CREATE TRIGGER tr_item_parent_container_history
                AFTER INSERT OR UPDATE OF parent_item_container_guid ON items
                FOR EACH ROW
                EXECUTE FUNCTION fn_item_parent_container_history();
                """);

            migrationBuilder.Sql("ALTER TABLE item_parent_container_history DROP COLUMN status;");

            migrationBuilder.AddColumn<Guid>(
                name: "lost_from_container_guid",
                table: "items",
                type: "uuid",
                nullable: true);
        }
    }
}
