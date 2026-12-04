using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ItemPartitionsChangedEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_item_events_items_container_guid",
                table: "item_events");

            migrationBuilder.RenameColumn(
                name: "container_guid",
                table: "item_events",
                newName: "item_guid");

            migrationBuilder.RenameIndex(
                name: "ix_item_events_container_guid",
                table: "item_events",
                newName: "ix_item_events_item_guid");

            migrationBuilder.AlterColumn<short>(
                name: "previous_band",
                table: "item_events",
                type: "smallint",
                nullable: true,
                oldClrType: typeof(short),
                oldType: "smallint");

            migrationBuilder.AlterColumn<short>(
                name: "new_band",
                table: "item_events",
                type: "smallint",
                nullable: true,
                oldClrType: typeof(short),
                oldType: "smallint");

            migrationBuilder.InsertData(
                table: "item_event_types",
                columns: new[] { "id", "name" },
                values: new object[] { (short)2, "PartitionsChanged" });

            migrationBuilder.AddForeignKey(
                name: "fk_item_events_items_item_guid",
                table: "item_events",
                column: "item_guid",
                principalTable: "items",
                principalColumn: "guid",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_item_events_items_item_guid",
                table: "item_events");

            // Partitions events have no capacity band, so they cannot stay once the bands are required again. The delete
            // trigger of the table removes their base rows.
            migrationBuilder.Sql("DELETE FROM item_events WHERE item_event_type = 2;");

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)2);

            migrationBuilder.RenameColumn(
                name: "item_guid",
                table: "item_events",
                newName: "container_guid");

            migrationBuilder.RenameIndex(
                name: "ix_item_events_item_guid",
                table: "item_events",
                newName: "ix_item_events_container_guid");

            migrationBuilder.AlterColumn<short>(
                name: "previous_band",
                table: "item_events",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0,
                oldClrType: typeof(short),
                oldType: "smallint",
                oldNullable: true);

            migrationBuilder.AlterColumn<short>(
                name: "new_band",
                table: "item_events",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0,
                oldClrType: typeof(short),
                oldType: "smallint",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "fk_item_events_items_container_guid",
                table: "item_events",
                column: "container_guid",
                principalTable: "items",
                principalColumn: "guid",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
