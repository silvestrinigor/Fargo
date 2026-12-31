using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261231183213_SupplyOrderReceipts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "supply_order_receipts",
            columns: table => new
            {
                guid = table.Column<Guid>(type: "uuid", nullable: false),
                supply_order_guid = table.Column<Guid>(type: "uuid", nullable: false),
                receiving_container_guid = table.Column<Guid>(type: "uuid", nullable: false),
                received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                actor_guid = table.Column<Guid>(type: "uuid", nullable: false),
                correlation_guid = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_supply_order_receipts", x => x.guid);
                table.ForeignKey(
                    name: "fk_supply_order_receipts_items_receiving_container_guid",
                    column: x => x.receiving_container_guid,
                    principalTable: "items",
                    principalColumn: "guid",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_supply_order_receipts_supply_orders_supply_order_guid",
                    column: x => x.supply_order_guid,
                    principalTable: "supply_orders",
                    principalColumn: "guid",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "supply_order_receipt_lines",
            columns: table => new
            {
                guid = table.Column<Guid>(type: "uuid", nullable: false),
                receipt_guid = table.Column<Guid>(type: "uuid", nullable: false),
                article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<double>(type: "double precision", nullable: false),
                created_item_guids = table.Column<Guid[]>(type: "uuid[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_supply_order_receipt_lines", x => x.guid);
                table.ForeignKey(
                    name: "fk_supply_order_receipt_lines_articles_article_guid",
                    column: x => x.article_guid,
                    principalTable: "articles",
                    principalColumn: "guid",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_supply_order_receipt_lines_supply_order_receipts_receipt_gu",
                    column: x => x.receipt_guid,
                    principalTable: "supply_order_receipts",
                    principalColumn: "guid",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_supply_order_receipt_lines_article_guid",
            table: "supply_order_receipt_lines",
            column: "article_guid");

        migrationBuilder.CreateIndex(
            name: "ix_supply_order_receipt_lines_receipt_guid",
            table: "supply_order_receipt_lines",
            column: "receipt_guid");

        migrationBuilder.CreateIndex(
            name: "ix_supply_order_receipts_correlation_guid",
            table: "supply_order_receipts",
            column: "correlation_guid");

        migrationBuilder.CreateIndex(
            name: "ix_supply_order_receipts_receiving_container_guid",
            table: "supply_order_receipts",
            column: "receiving_container_guid");

        migrationBuilder.CreateIndex(
            name: "ix_supply_order_receipts_supply_order_guid",
            table: "supply_order_receipts",
            column: "supply_order_guid");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "supply_order_receipt_lines");

        migrationBuilder.DropTable(
            name: "supply_order_receipts");
    }
}
