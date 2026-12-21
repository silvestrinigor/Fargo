using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenameSettingsPermissionsToSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 701,
                column: "name",
                value: "ReadSystem");

            migrationBuilder.UpdateData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 702,
                column: "name",
                value: "EditSystem");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 701,
                column: "name",
                value: "ReadSettings");

            migrationBuilder.UpdateData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 702,
                column: "name",
                value: "EditSettings");
        }
    }
}
