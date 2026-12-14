using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SplitStockEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Create the new tables, reference data and indexes before the data move needs them.
            migrationBuilder.CreateTable(
                name: "stock_event_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_event_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "stock_events",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    container_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_event_type = table.Column<short>(type: "smallint", nullable: false),
                    quantity = table.Column<double>(type: "double precision", nullable: false),
                    stock_effect = table.Column<short>(type: "smallint", nullable: false),
                    correlation_guid = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_events", x => x.guid);
                    table.ForeignKey(
                        name: "fk_stock_events_articles_article_guid",
                        column: x => x.article_guid,
                        principalTable: "articles",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_stock_events_events_guid",
                        column: x => x.guid,
                        principalTable: "events",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_stock_events_items_container_guid",
                        column: x => x.container_guid,
                        principalTable: "items",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_stock_events_stock_effects_stock_effect",
                        column: x => x.stock_effect,
                        principalTable: "stock_effects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_events_stock_event_types_stock_event_type",
                        column: x => x.stock_event_type,
                        principalTable: "stock_event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "event_types",
                columns: new[] { "id", "name" },
                values: new object[] { 7, "Stock" });

            migrationBuilder.InsertData(
                table: "stock_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "StockAdded" },
                    { (short)2, "StockRemoved" },
                    { (short)3, "StockMovedTo" },
                    { (short)4, "StockMovedFrom" },
                    { (short)5, "StockLost" },
                    { (short)6, "StockFound" },
                    { (short)7, "StockConsumed" },
                    { (short)8, "StockProduced" },
                    { (short)9, "StockOpeningBalance" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_stock_event_types_name",
                table: "stock_event_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_events_article_guid_container_guid",
                table: "stock_events",
                columns: new[] { "article_guid", "container_guid" });

            migrationBuilder.CreateIndex(
                name: "ix_stock_events_container_guid",
                table: "stock_events",
                column: "container_guid");

            migrationBuilder.CreateIndex(
                name: "ix_stock_events_correlation_guid",
                table: "stock_events",
                column: "correlation_guid");

            migrationBuilder.CreateIndex(
                name: "ix_stock_events_stock_effect",
                table: "stock_events",
                column: "stock_effect");

            migrationBuilder.CreateIndex(
                name: "ix_stock_events_stock_event_type",
                table: "stock_events",
                column: "stock_event_type");

            // 2. Move the stock rows of item_events into stock_events, keeping the same guid and base events row.
            migrationBuilder.MoveStockEventsToStockEvents();

            // 3. Move the metrics triggers and copy the retention scope.
            migrationBuilder.MoveStockTriggersToStockEvents();

            migrationBuilder.CopyContainerRetentionToStock();

            // 4. Drop the stock columns, indexes, foreign keys and reference rows from item_events.
            migrationBuilder.DropForeignKey(
                name: "fk_item_events_articles_article_guid",
                table: "item_events");

            migrationBuilder.DropForeignKey(
                name: "fk_item_events_stock_effects_stock_effect",
                table: "item_events");

            migrationBuilder.DropIndex(
                name: "ix_item_events_article_guid_item_guid",
                table: "item_events");

            migrationBuilder.DropIndex(
                name: "ix_item_events_stock_effect",
                table: "item_events");

            foreach (var type in new short[] { 12, 13, 14, 15, 16, 17, 18, 19, 20 })
            {
                migrationBuilder.DeleteData(
                    table: "item_event_types",
                    keyColumn: "id",
                    keyValue: type);
            }

            migrationBuilder.DropColumn(
                name: "article_guid",
                table: "item_events");

            migrationBuilder.DropColumn(
                name: "quantity",
                table: "item_events");

            migrationBuilder.DropColumn(
                name: "stock_effect",
                table: "item_events");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 1. Restore the stock columns, reference rows, indexes and foreign keys of item_events.
            migrationBuilder.AddColumn<Guid>(
                name: "article_guid",
                table: "item_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "quantity",
                table: "item_events",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "stock_effect",
                table: "item_events",
                type: "smallint",
                nullable: true);

            migrationBuilder.InsertData(
                table: "item_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)12, "StockAdded" },
                    { (short)13, "StockRemoved" },
                    { (short)14, "StockMovedTo" },
                    { (short)15, "StockMovedFrom" },
                    { (short)16, "StockLost" },
                    { (short)17, "StockFound" },
                    { (short)18, "StockConsumed" },
                    { (short)19, "StockProduced" },
                    { (short)20, "StockOpeningBalance" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_item_events_article_guid_item_guid",
                table: "item_events",
                columns: new[] { "article_guid", "item_guid" });

            migrationBuilder.CreateIndex(
                name: "ix_item_events_stock_effect",
                table: "item_events",
                column: "stock_effect");

            migrationBuilder.AddForeignKey(
                name: "fk_item_events_articles_article_guid",
                table: "item_events",
                column: "article_guid",
                principalTable: "articles",
                principalColumn: "guid",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_item_events_stock_effects_stock_effect",
                table: "item_events",
                column: "stock_effect",
                principalTable: "stock_effects",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // 2. Move the triggers and retention back, then the stock rows back into item_events.
            migrationBuilder.MoveStockTriggersBackToItemEvents();

            migrationBuilder.RemoveStockScopedRetention();

            migrationBuilder.MoveStockEventsBackToItemEvents();

            // 3. Drop the stock tables and the event type.
            migrationBuilder.DropTable(
                name: "stock_events");

            migrationBuilder.DropTable(
                name: "stock_event_types");

            migrationBuilder.DeleteData(
                table: "event_types",
                keyColumn: "id",
                keyValue: 7);
        }
    }
}
