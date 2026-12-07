using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveItemEventContainerLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_item_events_items_from_item_container_guid",
                table: "item_events");

            migrationBuilder.DropForeignKey(
                name: "fk_item_events_items_to_item_container_guid",
                table: "item_events");

            migrationBuilder.DropColumn(
                name: "from_no_container",
                table: "item_events");

            migrationBuilder.DropColumn(
                name: "to_no_container",
                table: "item_events");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "from_no_container",
                table: "item_events",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "to_no_container",
                table: "item_events",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Flags first: a missing container guid meant "no container". Then clear the guids of containers that were
            // deleted in the meantime, which the foreign keys would reject.
            migrationBuilder.Sql(@"
            UPDATE item_events SET
                from_no_container = (from_item_container_guid IS NULL),
                to_no_container = (to_item_container_guid IS NULL);");

            migrationBuilder.Sql(@"
            UPDATE item_events SET from_item_container_guid = NULL
            WHERE from_item_container_guid IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM items WHERE items.guid = item_events.from_item_container_guid);");

            migrationBuilder.Sql(@"
            UPDATE item_events SET to_item_container_guid = NULL
            WHERE to_item_container_guid IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM items WHERE items.guid = item_events.to_item_container_guid);");
            migrationBuilder.AddForeignKey(
                name: "fk_item_events_items_from_item_container_guid",
                table: "item_events",
                column: "from_item_container_guid",
                principalTable: "items",
                principalColumn: "guid",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_item_events_items_to_item_container_guid",
                table: "item_events",
                column: "to_item_container_guid",
                principalTable: "items",
                principalColumn: "guid",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
