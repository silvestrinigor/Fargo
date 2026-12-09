using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LostMassAndVolume : Migration
    {
        // ArticleType.Container is 5. The stored figures have no lost part yet, so every container is recalculated.
        private const string MarkEveryContainerDirty =
            """
            INSERT INTO item_container_metrics_dirty (container_guid)
            SELECT item.guid
            FROM items AS item
            INNER JOIN articles AS article ON article.guid = item.article_guid
            WHERE article.article_type = 5
            ON CONFLICT DO NOTHING;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "direct_lost_mass_in_grams",
                table: "item_container_metrics",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "direct_lost_volume_in_cubic_millimeters",
                table: "item_container_metrics",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.Sql(MarkEveryContainerDirty);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "direct_lost_mass_in_grams",
                table: "item_container_metrics");

            migrationBuilder.DropColumn(
                name: "direct_lost_volume_in_cubic_millimeters",
                table: "item_container_metrics");
        }
    }
}
