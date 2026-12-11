using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SplitArticleCreateAuditTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 108, "ArticleCreateVariation" },
                    { 109, "ArticleCreatePack" },
                    { 110, "ArticleCreateKit" },
                    { 111, "ArticleCreateContainer" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 108);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 109);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 110);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 111);
        }
    }
}
