using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DropArticleItemEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteArticleItemEventData();

            migrationBuilder.RenameCompactionTable("article_item_event_compactions", "article_stock_compactions");

            migrationBuilder.DropTable(
                name: "article_item_events");

            migrationBuilder.DropTable(
                name: "article_item_event_types");

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 19);

            migrationBuilder.DeleteData(
                table: "event_types",
                keyColumn: "id",
                keyValue: 0);
        }
        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameCompactionTable("article_stock_compactions", "article_item_event_compactions");

            migrationBuilder.CreateTable(
                name: "article_item_event_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_article_item_event_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "article_item_events",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    article_item_event_type = table.Column<short>(type: "smallint", nullable: false),
                    from_item_container_guid = table.Column<Guid>(type: "uuid", nullable: true),
                    item_guid = table.Column<Guid>(type: "uuid", nullable: true),
                    produced_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    quantity = table.Column<double>(type: "double precision", nullable: false),
                    to_item_container_guid = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_article_item_events", x => x.guid);
                    table.ForeignKey(
                        name: "fk_article_item_events_article_item_event_types_article_item_e",
                        column: x => x.article_item_event_type,
                        principalTable: "article_item_event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_article_item_events_articles_article_guid",
                        column: x => x.article_guid,
                        principalTable: "articles",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_article_item_events_events_guid",
                        column: x => x.guid,
                        principalTable: "events",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[] { 19, "ReadArticleItemEvents" });

            migrationBuilder.InsertData(
                table: "article_item_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Moved" },
                    { (short)2, "Added" },
                    { (short)3, "Removed" },
                    { (short)4, "OpeningBalance" },
                    { (short)5, "Lost" },
                    { (short)6, "Found" },
                    { (short)8, "Consumed" },
                    { (short)9, "Produced" },
                    { (short)10, "Assembled" },
                    { (short)11, "Disassembled" }
                });

            migrationBuilder.InsertData(
                table: "event_types",
                columns: new[] { "id", "name" },
                values: new object[] { 0, "Item" });

            migrationBuilder.CreateIndex(
                name: "ix_article_item_event_types_name",
                table: "article_item_event_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_article_item_events_article_guid",
                table: "article_item_events",
                column: "article_guid");

            migrationBuilder.CreateIndex(
                name: "ix_article_item_events_article_item_event_type",
                table: "article_item_events",
                column: "article_item_event_type");

            migrationBuilder.CreateIndex(
                name: "ix_article_item_events_from_item_container_guid",
                table: "article_item_events",
                column: "from_item_container_guid");

            migrationBuilder.CreateIndex(
                name: "ix_article_item_events_item_guid",
                table: "article_item_events",
                column: "item_guid");

            migrationBuilder.CreateIndex(
                name: "ix_article_item_events_to_item_container_guid",
                table: "article_item_events",
                column: "to_item_container_guid");

            migrationBuilder.CreateArticleItemEventTriggers();
        }
    }
}
