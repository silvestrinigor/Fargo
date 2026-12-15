using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContainerOwnedStockEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.MoveRemovedStockAuditLogsToLegacy();

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 206);

            migrationBuilder.AddColumn<Guid>(
                name: "article_guid",
                table: "item_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "correlation_guid",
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

            migrationBuilder.CreateTable(
                name: "stock_effects",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_effects", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 1001, "StockAdd" },
                    { 1002, "StockRemove" },
                    { 1003, "StockMove" },
                    { 1004, "StockMarkLost" },
                    { 1005, "StockMarkFound" },
                    { 1006, "StockAssemble" },
                    { 1007, "StockDisassemble" }
                });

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

            migrationBuilder.InsertData(
                table: "stock_effects",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Increase" },
                    { (short)2, "Decrease" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_item_events_article_guid_item_guid",
                table: "item_events",
                columns: new[] { "article_guid", "item_guid" });

            migrationBuilder.CreateIndex(
                name: "ix_item_events_correlation_guid",
                table: "item_events",
                column: "correlation_guid");

            migrationBuilder.CreateIndex(
                name: "ix_item_events_stock_effect",
                table: "item_events",
                column: "stock_effect");

            migrationBuilder.CreateIndex(
                name: "ix_stock_effects_name",
                table: "stock_effects",
                column: "name",
                unique: true);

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

            migrationBuilder.MoveEventTrackedStockToItemEvents();

            migrationBuilder.CreateStockEventMetricsTriggers();
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropStockEventMetricsTriggers();

            migrationBuilder.DeleteContainerOwnedStockEvents();

            migrationBuilder.DropForeignKey(
                name: "fk_item_events_articles_article_guid",
                table: "item_events");

            migrationBuilder.DropForeignKey(
                name: "fk_item_events_stock_effects_stock_effect",
                table: "item_events");

            migrationBuilder.DropTable(
                name: "stock_effects");

            migrationBuilder.DropIndex(
                name: "ix_item_events_article_guid_item_guid",
                table: "item_events");

            migrationBuilder.DropIndex(
                name: "ix_item_events_correlation_guid",
                table: "item_events");

            migrationBuilder.DropIndex(
                name: "ix_item_events_stock_effect",
                table: "item_events");

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 1001);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 1002);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 1003);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 1004);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 1005);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 1006);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 1007);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)12);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)13);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)14);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)15);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)16);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)17);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)18);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)19);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)20);

            migrationBuilder.DropColumn(
                name: "article_guid",
                table: "item_events");

            migrationBuilder.DropColumn(
                name: "correlation_guid",
                table: "item_events");

            migrationBuilder.DropColumn(
                name: "quantity",
                table: "item_events");

            migrationBuilder.DropColumn(
                name: "stock_effect",
                table: "item_events");

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[] { 206, "ArticleItemEventCreate" });
        }
    }
}
