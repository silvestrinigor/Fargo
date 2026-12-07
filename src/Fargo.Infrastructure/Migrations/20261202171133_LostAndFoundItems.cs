using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LostAndFoundItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "lost_from_container_guid",
                table: "items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "status",
                table: "items",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.CreateTable(
                name: "item_status_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_item_status_types", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[] { 60, "MarkItemLost" });

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[] { 207, "ItemSetLost" });

            migrationBuilder.InsertData(
                table: "item_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)5, "Lost" },
                    { (short)6, "Found" }
                });

            migrationBuilder.InsertData(
                table: "item_status_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Active" },
                    { (short)2, "Lost" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_items_status",
                table: "items",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_item_status_types_name",
                table: "item_status_types",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_items_item_status_types_status",
                table: "items",
                column: "status",
                principalTable: "item_status_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // The administrators may mark items lost, like the other permissions added with their feature.
            migrationBuilder.Sql(@"
                INSERT INTO user_group_permissions (user_group_guid, action_type)
                SELECT g.guid, 60
                FROM user_groups g
                WHERE g.guid = '00000000-0000-0000-0000-000000000003'
                ON CONFLICT DO NOTHING;

                INSERT INTO actor_permissions (actor_guid, action_type)
                SELECT x.guid, 60
                FROM actors x
                WHERE x.guid = '00000000-0000-0000-0000-000000000004'
                ON CONFLICT DO NOTHING;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Lost and found events have no meaning without the types, and deleting the events row cascades to item_events.
            migrationBuilder.Sql(@"
                DELETE FROM user_group_permissions WHERE action_type = 60;
                DELETE FROM actor_permissions WHERE action_type = 60;
                DELETE FROM events WHERE guid IN (SELECT guid FROM item_events WHERE item_event_type IN (5, 6));
            ");

            migrationBuilder.DropForeignKey(
                name: "fk_items_item_status_types_status",
                table: "items");

            migrationBuilder.DropTable(
                name: "item_status_types");

            migrationBuilder.DropIndex(
                name: "ix_items_status",
                table: "items");

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 60);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 207);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)5);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)6);

            migrationBuilder.DropColumn(
                name: "lost_from_container_guid",
                table: "items");

            migrationBuilder.DropColumn(
                name: "status",
                table: "items");
        }
    }
}
