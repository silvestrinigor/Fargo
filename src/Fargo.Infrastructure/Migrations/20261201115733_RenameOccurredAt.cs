using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RenameOccurredAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "occured_at",
                table: "events",
                newName: "occurred_at");

            migrationBuilder.RenameIndex(
                name: "ix_events_occured_at",
                table: "events",
                newName: "ix_events_occurred_at");

            migrationBuilder.RenameColumn(
                name: "occured_at",
                table: "authentication_attempt",
                newName: "occurred_at");

            migrationBuilder.RenameIndex(
                name: "ix_authentication_attempt_ip_address_actor_identifier_occured_",
                table: "authentication_attempt",
                newName: "ix_authentication_attempt_ip_address_actor_identifier_occurred");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "occurred_at",
                table: "events",
                newName: "occured_at");

            migrationBuilder.RenameIndex(
                name: "ix_events_occurred_at",
                table: "events",
                newName: "ix_events_occured_at");

            migrationBuilder.RenameColumn(
                name: "occurred_at",
                table: "authentication_attempt",
                newName: "occured_at");

            migrationBuilder.RenameIndex(
                name: "ix_authentication_attempt_ip_address_actor_identifier_occurred",
                table: "authentication_attempt",
                newName: "ix_authentication_attempt_ip_address_actor_identifier_occured_");
        }
    }
}
