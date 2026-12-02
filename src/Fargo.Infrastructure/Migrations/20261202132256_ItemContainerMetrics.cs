using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ItemContainerMetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "item_container_metrics",
                columns: table => new
                {
                    container_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    direct_contained_mass_in_grams = table.Column<double>(type: "double precision", nullable: false),
                    unknown_mass_count = table.Column<int>(type: "integer", nullable: false),
                    calculated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_item_container_metrics", x => x.container_guid);
                    table.ForeignKey(
                        name: "fk_item_container_metrics_items_container_guid",
                        column: x => x.container_guid,
                        principalTable: "items",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "item_container_metrics_dirty",
                columns: table => new
                {
                    container_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    marked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "clock_timestamp()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_item_container_metrics_dirty", x => x.container_guid);
                });

            migrationBuilder.CreateIndex(
                name: "ix_item_container_metrics_dirty_marked_at",
                table: "item_container_metrics_dirty",
                column: "marked_at");

            migrationBuilder.CreateContainerMetricsTriggers();

            // Marks every existing container, so the figures of the data that is already there are calculated by the
            // maintenance service. Until it has, a read calculates the container it asks about on the spot.
            migrationBuilder.Sql(
                """
                INSERT INTO item_container_metrics_dirty (container_guid)
                SELECT item.guid
                FROM items AS item
                INNER JOIN articles AS article ON article.guid = item.article_guid
                WHERE article.article_type = 5
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropContainerMetricsTriggers();

            migrationBuilder.DropTable(
                name: "item_container_metrics");

            migrationBuilder.DropTable(
                name: "item_container_metrics_dirty");
        }
    }
}
