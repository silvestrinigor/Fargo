using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class KitComponentsCompositeKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "pk_article_kit_components",
                table: "article_kit_components");

            migrationBuilder.AddPrimaryKey(
                name: "pk_article_kit_components",
                table: "article_kit_components",
                columns: new[] { "kit_article_guid", "from_article_guid" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "pk_article_kit_components",
                table: "article_kit_components");

            migrationBuilder.AddPrimaryKey(
                name: "pk_article_kit_components",
                table: "article_kit_components",
                column: "kit_article_guid");
        }
    }
}
