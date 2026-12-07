using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddArticleUnitValueScoreAndIsActive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "articles",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "unit_value_score",
                table: "articles",
                type: "integer",
                nullable: true);

            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[] { 46, "ActivateArticle" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_articles_unit_value_score",
                table: "articles",
                sql: "unit_value_score IS NULL OR unit_value_score BETWEEN 1 AND 10");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_articles_unit_value_score",
                table: "articles");

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 46);

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "articles");

            migrationBuilder.DropColumn(
                name: "unit_value_score",
                table: "articles");
        }
    }
}
