using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContainerAreaCapacity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "direct_contained_area_in_square_millimeters",
                table: "item_container_metrics",
                type: "double precision",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "unknown_area_count",
                table: "item_container_metrics",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<short>(
                name: "max_area_unit",
                table: "article_containers",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "max_area_value",
                table: "article_containers",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "max_area_in_square_millimeters",
                table: "article_containers",
                type: "double precision",
                nullable: true,
                computedColumnSql: "CASE max_area_unit WHEN 1 THEN max_area_value * 1 WHEN 2 THEN max_area_value * 100 WHEN 3 THEN max_area_value * 1000000 WHEN 4 THEN max_area_value * 645.16 WHEN 5 THEN max_area_value * 92903.04 END",
                stored: true);

            migrationBuilder.CreateTable(
                name: "unit_area_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unit_area_types", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "unit_area_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "SquareMillimeter" },
                    { (short)2, "SquareCentimeter" },
                    { (short)3, "SquareMeter" },
                    { (short)4, "SquareInch" },
                    { (short)5, "SquareFoot" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_article_containers_max_area_unit",
                table: "article_containers",
                column: "max_area_unit");

            migrationBuilder.AddCheckConstraint(
                name: "ck_article_containers_max_area_value_and_unit",
                table: "article_containers",
                sql: "(max_area_value IS NULL) = (max_area_unit IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_unit_area_types_name",
                table: "unit_area_types",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_article_containers_unit_area_types_max_area_unit",
                table: "article_containers",
                column: "max_area_unit",
                principalTable: "unit_area_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.CreateArticleFootprintTrigger();

            // The stored figures have no floor space yet. Marking every container makes the maintenance service calculate it,
            // and a read calculates a marked container on the spot meanwhile.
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
            migrationBuilder.DropArticleFootprintTrigger();

            migrationBuilder.DropForeignKey(
                name: "fk_article_containers_unit_area_types_max_area_unit",
                table: "article_containers");

            migrationBuilder.DropTable(
                name: "unit_area_types");

            migrationBuilder.DropIndex(
                name: "ix_article_containers_max_area_unit",
                table: "article_containers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_containers_max_area_value_and_unit",
                table: "article_containers");

            migrationBuilder.DropColumn(
                name: "max_area_in_square_millimeters",
                table: "article_containers");

            migrationBuilder.DropColumn(
                name: "direct_contained_area_in_square_millimeters",
                table: "item_container_metrics");

            migrationBuilder.DropColumn(
                name: "unknown_area_count",
                table: "item_container_metrics");

            migrationBuilder.DropColumn(
                name: "max_area_unit",
                table: "article_containers");

            migrationBuilder.DropColumn(
                name: "max_area_value",
                table: "article_containers");
        }
    }
}
