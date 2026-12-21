using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CleanUpAuditLogModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Legacy audit logs reference a command that no longer exists; remove them before the type goes away,
            // otherwise the foreign key blocks dropping the reference row.
            migrationBuilder.Sql("DELETE FROM audit_logs WHERE audit_log_type = 99;");

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 99);

            migrationBuilder.DropColumn(
                name: "is_llm_request",
                table: "audit_logs");

            migrationBuilder.UpdateData(
                table: "audit_source_types",
                keyColumn: "id",
                keyValue: 1,
                column: "name",
                value: "Api");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_llm_request",
                table: "audit_logs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[] { 99, "Legacy" });

            migrationBuilder.UpdateData(
                table: "audit_source_types",
                keyColumn: "id",
                keyValue: 1,
                column: "name",
                value: "Http");
        }
    }
}
