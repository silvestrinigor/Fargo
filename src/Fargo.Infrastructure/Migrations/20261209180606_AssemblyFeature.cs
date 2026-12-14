using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AssemblyFeature : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "operation_guid",
                table: "article_item_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "assemblies",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    direction = table.Column<short>(type: "smallint", nullable: false),
                    article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<double>(type: "double precision", nullable: false),
                    source_container_guid = table.Column<Guid>(type: "uuid", nullable: true),
                    destination_container_guid = table.Column<Guid>(type: "uuid", nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_guid = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assemblies", x => x.guid);
                    table.ForeignKey(
                        name: "fk_assemblies_articles_article_guid",
                        column: x => x.article_guid,
                        principalTable: "articles",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[] { 61, "AssembleArticle" });

            migrationBuilder.InsertData(
                table: "article_item_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)8, "Consumed" },
                    { (short)9, "Produced" }
                });

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 106, "ArticleAssemble" },
                    { 107, "ArticleDisassemble" }
                });

            migrationBuilder.InsertData(
                table: "item_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)8, "Consumed" },
                    { (short)9, "Restored" }
                });

            migrationBuilder.InsertData(
                table: "item_status_types",
                columns: new[] { "id", "name" },
                values: new object[] { (short)3, "Consumed" });

            migrationBuilder.CreateIndex(
                name: "ix_items_article_guid_status",
                table: "items",
                columns: new[] { "article_guid", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_article_item_events_operation_guid",
                table: "article_item_events",
                column: "operation_guid");

            migrationBuilder.CreateIndex(
                name: "ix_assemblies_article_guid",
                table: "assemblies",
                column: "article_guid");

            // Assembling consumes a component into a kit item, which is not a container. The metrics trigger must mark
            // only the container the component left, not the kit item. Filter the parents it marks to container-type items.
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
                            SELECT parents.guid
                            FROM (VALUES (OLD.parent_item_container_guid), (NEW.parent_item_container_guid)) AS parents(guid)
                            JOIN items p ON p.guid = parents.guid
                            JOIN articles a ON a.guid = p.article_guid
                            WHERE parents.guid IS NOT NULL AND a.article_type = 5
                            ON CONFLICT DO NOTHING;
                        ELSIF OLD.status IS DISTINCT FROM NEW.status AND NEW.parent_item_container_guid IS NOT NULL THEN
                            INSERT INTO item_container_metrics_dirty (container_guid)
                            SELECT NEW.parent_item_container_guid
                            WHERE EXISTS (
                                SELECT 1 FROM items p JOIN articles a ON a.guid = p.article_guid
                                WHERE p.guid = NEW.parent_item_container_guid AND a.article_type = 5)
                            ON CONFLICT DO NOTHING;
                        END IF;
                    END IF;

                    RETURN NULL;
                END;
                $$ LANGUAGE plpgsql;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Restore the metrics trigger that marked every changed parent, container or not.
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

            migrationBuilder.DropTable(
                name: "assemblies");

            migrationBuilder.DropIndex(
                name: "ix_items_article_guid_status",
                table: "items");

            migrationBuilder.DropIndex(
                name: "ix_article_item_events_operation_guid",
                table: "article_item_events");

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 61);

            migrationBuilder.DeleteData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)8);

            migrationBuilder.DeleteData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)9);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 106);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 107);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)8);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)9);

            migrationBuilder.DeleteData(
                table: "item_status_types",
                keyColumn: "id",
                keyValue: (short)3);

            migrationBuilder.DropColumn(
                name: "operation_guid",
                table: "article_item_events");
        }
    }
}
