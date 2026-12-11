using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFixItemActionAndEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[] { 62, "FixItem" });

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[] { 208, "ItemSetFixed" });

            migrationBuilder.InsertData(
                table: "item_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)10, "Fixed" },
                    { (short)11, "Unfixed" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 62);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 208);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)10);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)11);
        }
    }
}
