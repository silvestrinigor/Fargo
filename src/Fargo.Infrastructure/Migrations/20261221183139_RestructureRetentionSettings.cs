using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RestructureRetentionSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The per-event-type EventRetention setting is gone, so drop any stored values before removing its lookup
            // row (the settings table has a foreign key to setting_keys). Non-stock events are no longer purged on a
            // schedule, and stock retention moves to the new StockEventRetention key, set fresh by an administrator.
            migrationBuilder.Sql("DELETE FROM settings WHERE key = 1;");

            migrationBuilder.DeleteData(
                table: "setting_keys",
                keyColumn: "id",
                keyValue: (short)1);

            migrationBuilder.InsertData(
                table: "setting_keys",
                columns: new[] { "id", "name" },
                values: new object[] { (short)3, "StockEventRetention" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "setting_keys",
                keyColumn: "id",
                keyValue: (short)3);

            migrationBuilder.InsertData(
                table: "setting_keys",
                columns: new[] { "id", "name" },
                values: new object[] { (short)1, "EventRetention" });
        }
    }
}
