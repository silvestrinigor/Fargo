using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <summary>
    /// Renames the event tables of the articles to <c>article_item_events</c> and the event tables of the container
    /// items (<c>container_events</c>) to <c>item_events</c>. Written by hand: the scaffolded version dropped and
    /// created the tables, which would lose the stored events.
    /// </summary>
    public partial class RenameItemEvents : Migration
    {
        // The tables of the article events move first, which frees the item_events and item_event_types names.
        private static readonly Stage[] Stages =
        [
            new Stage(
                Tables:
                [
                    ("item_events", "article_item_events"),
                    ("item_event_types", "article_item_event_types"),
                    ("item_event_compactions", "article_item_event_compactions"),
                ],
                Columns:
                [
                    ("article_item_events", "item_event_type", "article_item_event_type"),
                ],
                Constraints:
                [
                    ("article_item_events", "PK_item_events", "PK_article_item_events"),
                    ("article_item_events", "fk_item_events_articles_article_guid", "fk_article_item_events_articles_article_guid"),
                    ("article_item_events", "fk_item_events_events_guid", "fk_article_item_events_events_guid"),
                    ("article_item_events", "fk_item_events_item_event_types_item_event_type", "fk_article_item_events_article_item_event_types_article_item_e"),
                    ("article_item_event_types", "pk_item_event_types", "pk_article_item_event_types"),
                    ("article_item_event_compactions", "pk_item_event_compactions", "pk_article_item_event_compactions"),
                    ("article_item_event_compactions", "fk_item_event_compactions_articles_article_guid", "fk_article_item_event_compactions_articles_article_guid"),
                ],
                Indexes:
                [
                    ("ix_item_events_article_guid", "ix_article_item_events_article_guid"),
                    ("ix_item_events_from_item_container_guid", "ix_article_item_events_from_item_container_guid"),
                    ("ix_item_events_item_event_type", "ix_article_item_events_article_item_event_type"),
                    ("ix_item_events_item_guid", "ix_article_item_events_item_guid"),
                    ("ix_item_events_to_item_container_guid", "ix_article_item_events_to_item_container_guid"),
                    ("ix_item_event_types_name", "ix_article_item_event_types_name"),
                    ("ix_item_event_compactions_article_guid", "ix_article_item_event_compactions_article_guid"),
                ],
                Triggers:
                [
                    ("article_item_events", "tr_item_events_delete_base_row", "tr_article_item_events_delete_base_row"),
                ]),
            new Stage(
                Tables:
                [
                    ("container_events", "item_events"),
                    ("container_event_types", "item_event_types"),
                ],
                Columns:
                [
                    ("item_events", "container_event_type", "item_event_type"),
                ],
                Constraints:
                [
                    ("item_events", "PK_container_events", "PK_item_events"),
                    ("item_events", "ck_container_events_max_mass_value_and_unit", "ck_item_events_max_mass_value_and_unit"),
                    ("item_events", "ck_container_events_used_mass_value_and_unit", "ck_item_events_used_mass_value_and_unit"),
                    ("item_events", "fk_container_events_capacity_bands_new_band", "fk_item_events_capacity_bands_new_band"),
                    ("item_events", "fk_container_events_capacity_bands_previous_band", "fk_item_events_capacity_bands_previous_band"),
                    ("item_events", "fk_container_events_container_event_types_container_event_type", "fk_item_events_item_event_types_item_event_type"),
                    ("item_events", "fk_container_events_events_guid", "fk_item_events_events_guid"),
                    ("item_events", "fk_container_events_items_container_guid", "fk_item_events_items_container_guid"),
                    ("item_events", "fk_container_events_unit_mass_types_max_mass_unit", "fk_item_events_unit_mass_types_max_mass_unit"),
                    ("item_events", "fk_container_events_unit_mass_types_used_mass_unit", "fk_item_events_unit_mass_types_used_mass_unit"),
                    ("item_event_types", "pk_container_event_types", "pk_item_event_types"),
                ],
                Indexes:
                [
                    ("ix_container_events_container_event_type", "ix_item_events_item_event_type"),
                    ("ix_container_events_container_guid", "ix_item_events_container_guid"),
                    ("ix_container_events_max_mass_unit", "ix_item_events_max_mass_unit"),
                    ("ix_container_events_new_band", "ix_item_events_new_band"),
                    ("ix_container_events_previous_band", "ix_item_events_previous_band"),
                    ("ix_container_events_used_mass_unit", "ix_item_events_used_mass_unit"),
                    ("ix_container_event_types_name", "ix_item_event_types_name"),
                ],
                Triggers:
                [
                    ("item_events", "tr_container_events_delete_base_row", "tr_item_events_delete_base_row"),
                ]),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var stage in Stages)
            {
                Apply(migrationBuilder, stage, reverse: false);
            }

            ReplaceMetricsFunctions(migrationBuilder, "article_item_events");

            migrationBuilder.Sql("UPDATE action_types SET name = 'ReadArticleItemEvents' WHERE id = 19;");
            migrationBuilder.Sql("UPDATE action_types SET name = 'ReadItemEvents' WHERE id = 59;");
            migrationBuilder.Sql("UPDATE audit_log_types SET name = 'ArticleItemEventCreate' WHERE id = 206;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE audit_log_types SET name = 'ItemEventCreate' WHERE id = 206;");
            migrationBuilder.Sql("UPDATE action_types SET name = 'ReadContainerEvents' WHERE id = 59;");
            migrationBuilder.Sql("UPDATE action_types SET name = 'ReadItemEvents' WHERE id = 19;");

            for (var i = Stages.Length - 1; i >= 0; i--)
            {
                Apply(migrationBuilder, Stages[i], reverse: true);
            }

            ReplaceMetricsFunctions(migrationBuilder, "item_events");
        }

        private static void Apply(MigrationBuilder migrationBuilder, Stage stage, bool reverse)
        {
            // Going back, the tables are renamed last, so the other objects are still reached by the new table name.
            if (!reverse)
            {
                foreach (var (oldName, newName) in stage.Tables)
                {
                    migrationBuilder.Sql($"ALTER TABLE {oldName} RENAME TO {newName};");
                }
            }

            foreach (var (table, oldName, newName) in stage.Columns)
            {
                var (from, to) = reverse ? (newName, oldName) : (oldName, newName);
                migrationBuilder.Sql($"ALTER TABLE {table} RENAME COLUMN {from} TO {to};");
            }

            foreach (var (table, oldName, newName) in stage.Constraints)
            {
                var (from, to) = reverse ? (newName, oldName) : (oldName, newName);
                migrationBuilder.Sql($"ALTER TABLE {table} RENAME CONSTRAINT \"{from}\" TO \"{to}\";");
            }

            foreach (var (oldName, newName) in stage.Indexes)
            {
                var (from, to) = reverse ? (newName, oldName) : (oldName, newName);
                migrationBuilder.Sql($"ALTER INDEX \"{from}\" RENAME TO \"{to}\";");
            }

            foreach (var (table, oldName, newName) in stage.Triggers)
            {
                var (from, to) = reverse ? (newName, oldName) : (oldName, newName);
                migrationBuilder.Sql($"ALTER TRIGGER {from} ON {table} RENAME TO {to};");
            }

            if (reverse)
            {
                foreach (var (oldName, newName) in stage.Tables)
                {
                    migrationBuilder.Sql($"ALTER TABLE {newName} RENAME TO {oldName};");
                }
            }
        }

        // Function bodies are not rewritten when a table is renamed.
        private static void ReplaceMetricsFunctions(MigrationBuilder migrationBuilder, string articleEventsTable)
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
                        SELECT DISTINCT to_item_container_guid FROM {articleEventsTable}
                        WHERE article_guid = NEW.guid AND item_guid IS NULL AND to_item_container_guid IS NOT NULL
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
                        SELECT DISTINCT to_item_container_guid FROM {articleEventsTable}
                        WHERE article_guid = NEW.article_guid AND item_guid IS NULL AND to_item_container_guid IS NOT NULL
                        ON CONFLICT DO NOTHING;
                    END IF;

                    RETURN NULL;
                END;
                $$ LANGUAGE plpgsql;
                """);
        }

        private sealed record Stage(
            (string Old, string New)[] Tables,
            (string Table, string Old, string New)[] Columns,
            (string Table, string Old, string New)[] Constraints,
            (string Old, string New)[] Indexes,
            (string Table, string Old, string New)[] Triggers);
    }
}
