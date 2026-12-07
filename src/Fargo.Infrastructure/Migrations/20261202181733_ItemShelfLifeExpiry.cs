using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ItemShelfLifeExpiry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expired_notified_at",
                table: "items",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expires_at",
                table: "items",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "produced_at",
                table: "items",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "produced_at",
                table: "item_events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.InsertData(
                table: "item_event_types",
                columns: new[] { "id", "name" },
                values: new object[] { (short)7, "Expired" });

            migrationBuilder.CreateIndex(
                name: "ix_items_expires_at",
                table: "items",
                column: "expires_at",
                filter: "expires_at IS NOT NULL");

            migrationBuilder.CreateItemExpiryTrigger();
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropItemExpiryTrigger();

            // Expired events have no meaning without their type; deleting the events row cascades to item_events.
            migrationBuilder.Sql("DELETE FROM events WHERE guid IN (SELECT guid FROM item_events WHERE item_event_type = 7);");

            migrationBuilder.DropIndex(
                name: "ix_items_expires_at",
                table: "items");

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)7);

            migrationBuilder.DropColumn(
                name: "expired_notified_at",
                table: "items");

            migrationBuilder.DropColumn(
                name: "expires_at",
                table: "items");

            migrationBuilder.DropColumn(
                name: "produced_at",
                table: "items");

            migrationBuilder.DropColumn(
                name: "produced_at",
                table: "item_events");
        }
    }
}
