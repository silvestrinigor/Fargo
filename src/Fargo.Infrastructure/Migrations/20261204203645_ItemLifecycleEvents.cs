using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <summary>
    /// Gives entity-tracked items their own history in <c>item_events</c> (created, moved, lost, found, expired) and
    /// renames the stock types of <c>article_item_events</c> to moved, added and removed.
    /// </summary>
    /// <remarks>
    /// Up copies the history that the existing items have in the stock ledger into <c>item_events</c>, each copy with
    /// its own <c>events</c> row, then moves the expiry out of the ledger, because it changes no stock. Down puts the
    /// expiries back in the ledger and deletes the copied history, which the ledger still has.
    /// </remarks>
    public partial class ItemLifecycleEvents : Migration
    {
        // EventType.Container, the retention scope of item events, and EventType.Item, the one of the stock ledger.
        private const int ItemEventsEventType = 6;

        private const int LedgerEventType = 0;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "from_item_container_guid",
                table: "item_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "to_item_container_guid",
                table: "item_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.InsertData(
                table: "item_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)3, "Created" },
                    { (short)4, "Moved" },
                    { (short)5, "Lost" },
                    { (short)6, "Found" },
                    { (short)7, "Expired" }
                });

            // Ledger types: 1 movement, 2 creation, 5 lost, 6 found, 7 expired. The events of deleted items are not
            // copied: an item's history goes with it.
            migrationBuilder.Sql(
                """
                CREATE TEMPORARY TABLE item_history_copy ON COMMIT DROP AS
                SELECT
                    gen_random_uuid() AS guid,
                    ledger.item_guid,
                    CASE ledger.article_item_event_type
                        WHEN 2 THEN 3
                        WHEN 1 THEN 4
                        WHEN 5 THEN 5
                        WHEN 6 THEN 6
                        WHEN 7 THEN 7
                    END::smallint AS item_event_type,
                    ledger.from_item_container_guid,
                    ledger.to_item_container_guid,
                    event.occurred_at,
                    event.actor_guid
                FROM article_item_events AS ledger
                INNER JOIN events AS event
                    ON event.guid = ledger.guid
                WHERE ledger.item_guid IS NOT NULL
                  AND ledger.article_item_event_type IN (1, 2, 5, 6, 7)
                  AND EXISTS (SELECT 1 FROM items WHERE items.guid = ledger.item_guid);
                """);

            migrationBuilder.Sql(
                $"""
                INSERT INTO events (guid, event_type, occurred_at, actor_guid)
                SELECT guid, {ItemEventsEventType}, occurred_at, actor_guid FROM item_history_copy;
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO item_events (guid, item_guid, item_event_type, from_item_container_guid, to_item_container_guid)
                SELECT guid, item_guid, item_event_type, from_item_container_guid, to_item_container_guid
                FROM item_history_copy;
                """);

            // Deleting the base rows cascades to the ledger rows.
            migrationBuilder.Sql(
                "DELETE FROM events WHERE guid IN (SELECT guid FROM article_item_events WHERE article_item_event_type = 7);");

            migrationBuilder.DeleteData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)7);

            migrationBuilder.UpdateData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)1,
                column: "name",
                value: "Moved");

            migrationBuilder.UpdateData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)2,
                column: "name",
                value: "Added");

            migrationBuilder.UpdateData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)3,
                column: "name",
                value: "Removed");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "article_item_event_types",
                columns: new[] { "id", "name" },
                values: new object[] { (short)7, "Expired" });

            migrationBuilder.Sql(
                """
                CREATE TEMPORARY TABLE item_expiry_copy ON COMMIT DROP AS
                SELECT
                    gen_random_uuid() AS guid,
                    history.item_guid,
                    items.article_guid,
                    event.occurred_at,
                    event.actor_guid
                FROM item_events AS history
                INNER JOIN events AS event
                    ON event.guid = history.guid
                INNER JOIN items
                    ON items.guid = history.item_guid
                WHERE history.item_event_type = 7;
                """);

            migrationBuilder.Sql(
                $"""
                INSERT INTO events (guid, event_type, occurred_at, actor_guid)
                SELECT guid, {LedgerEventType}, occurred_at, actor_guid FROM item_expiry_copy;
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO article_item_events (guid, article_guid, article_item_event_type, item_guid, quantity)
                SELECT guid, article_guid, 7, item_guid, 1 FROM item_expiry_copy;
                """);

            migrationBuilder.Sql(
                "DELETE FROM events WHERE guid IN (SELECT guid FROM item_events WHERE item_event_type BETWEEN 3 AND 7);");

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)3);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)4);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)5);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)6);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)7);

            migrationBuilder.DropColumn(
                name: "from_item_container_guid",
                table: "item_events");

            migrationBuilder.DropColumn(
                name: "to_item_container_guid",
                table: "item_events");

            migrationBuilder.UpdateData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)1,
                column: "name",
                value: "Moviment");

            migrationBuilder.UpdateData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)2,
                column: "name",
                value: "Creation");

            migrationBuilder.UpdateData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)3,
                column: "name",
                value: "Deletion");
        }
    }
}
