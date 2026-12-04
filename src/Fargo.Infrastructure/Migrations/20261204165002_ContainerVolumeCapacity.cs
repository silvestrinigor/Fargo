using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContainerVolumeCapacity : Migration
    {
        // ArticleType.Container is 5. Enum members are append-only, so the value is stable.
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
            migrationBuilder.DropArticleFootprintTrigger();

            migrationBuilder.DropForeignKey(
                name: "fk_article_containers_unit_area_types_max_area_unit",
                table: "article_containers");

            migrationBuilder.DropTable(
                name: "unit_area_types");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_containers_max_area_value_and_unit",
                table: "article_containers");

            migrationBuilder.DropColumn(
                name: "max_area_in_square_millimeters",
                table: "article_containers");

            migrationBuilder.RenameColumn(
                name: "unknown_area_count",
                table: "item_container_metrics",
                newName: "unknown_volume_count");

            migrationBuilder.RenameColumn(
                name: "direct_contained_area_in_square_millimeters",
                table: "item_container_metrics",
                newName: "direct_contained_volume_in_cubic_millimeters");

            migrationBuilder.RenameColumn(
                name: "max_area_value",
                table: "article_containers",
                newName: "max_volume_value");

            migrationBuilder.RenameColumn(
                name: "max_area_unit",
                table: "article_containers",
                newName: "max_volume_unit");

            migrationBuilder.RenameIndex(
                name: "ix_article_containers_max_area_unit",
                table: "article_containers",
                newName: "ix_article_containers_max_volume_unit");

            // A maximum area has no volume equivalent, so the renamed maximums are cleared rather than read as volumes.
            migrationBuilder.Sql("UPDATE article_containers SET max_volume_value = NULL, max_volume_unit = NULL;");

            migrationBuilder.AddColumn<double>(
                name: "max_volume_in_cubic_millimeters",
                table: "article_containers",
                type: "double precision",
                nullable: true,
                computedColumnSql: "CASE max_volume_unit WHEN 1 THEN max_volume_value * 1 WHEN 2 THEN max_volume_value * 1000 WHEN 3 THEN max_volume_value * 1000000000 WHEN 4 THEN max_volume_value * 16387.064 WHEN 5 THEN max_volume_value * 28316846.592 END",
                stored: true);

            migrationBuilder.CreateTable(
                name: "unit_volume_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unit_volume_types", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "unit_volume_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "CubicMillimeter" },
                    { (short)2, "CubicCentimeter" },
                    { (short)3, "CubicMeter" },
                    { (short)4, "CubicInch" },
                    { (short)5, "CubicFoot" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_article_containers_max_volume_value_and_unit",
                table: "article_containers",
                sql: "(max_volume_value IS NULL) = (max_volume_unit IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_unit_volume_types_name",
                table: "unit_volume_types",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_article_containers_unit_volume_types_max_volume_unit",
                table: "article_containers",
                column: "max_volume_unit",
                principalTable: "unit_volume_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.CreateArticleVolumeTrigger();

            // The stored figures still hold floor space. Marking every container makes the maintenance service calculate the
            // volume, and a read calculates a marked container on the spot meanwhile.
            migrationBuilder.Sql(MarkEveryContainerDirty);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropArticleVolumeTrigger();

            migrationBuilder.DropForeignKey(
                name: "fk_article_containers_unit_volume_types_max_volume_unit",
                table: "article_containers");

            migrationBuilder.DropTable(
                name: "unit_volume_types");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_containers_max_volume_value_and_unit",
                table: "article_containers");

            migrationBuilder.DropColumn(
                name: "max_volume_in_cubic_millimeters",
                table: "article_containers");

            migrationBuilder.RenameColumn(
                name: "unknown_volume_count",
                table: "item_container_metrics",
                newName: "unknown_area_count");

            migrationBuilder.RenameColumn(
                name: "direct_contained_volume_in_cubic_millimeters",
                table: "item_container_metrics",
                newName: "direct_contained_area_in_square_millimeters");

            migrationBuilder.RenameColumn(
                name: "max_volume_value",
                table: "article_containers",
                newName: "max_area_value");

            migrationBuilder.RenameColumn(
                name: "max_volume_unit",
                table: "article_containers",
                newName: "max_area_unit");

            migrationBuilder.RenameIndex(
                name: "ix_article_containers_max_volume_unit",
                table: "article_containers",
                newName: "ix_article_containers_max_area_unit");

            // A maximum volume has no area equivalent, so the renamed maximums are cleared rather than read as areas.
            migrationBuilder.Sql("UPDATE article_containers SET max_area_value = NULL, max_area_unit = NULL;");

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

            migrationBuilder.Sql(MarkEveryContainerDirty);
        }
    }
}
