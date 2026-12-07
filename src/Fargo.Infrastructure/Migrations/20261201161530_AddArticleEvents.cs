using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddArticleEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "article_event_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_article_event_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "article_events",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    article_event_type = table.Column<short>(type: "smallint", nullable: false),
                    changed_fields = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_article_events", x => x.guid);
                    table.ForeignKey(
                        name: "fk_article_events_article_event_types_article_event_type",
                        column: x => x.article_event_type,
                        principalTable: "article_event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_article_events_articles_article_guid",
                        column: x => x.article_guid,
                        principalTable: "articles",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_article_events_events_guid",
                        column: x => x.guid,
                        principalTable: "events",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[] { 47, "ReadArticleEvents" });

            migrationBuilder.InsertData(
                table: "article_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Created" },
                    { (short)2, "Edited" },
                    { (short)3, "Activated" },
                    { (short)4, "Deactivated" },
                    { (short)5, "PartitionsChanged" }
                });

            migrationBuilder.InsertData(
                table: "event_types",
                columns: new[] { "id", "name" },
                values: new object[] { 1, "Article" });

            migrationBuilder.CreateIndex(
                name: "ix_article_event_types_name",
                table: "article_event_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_article_events_article_event_type",
                table: "article_events",
                column: "article_event_type");

            migrationBuilder.CreateIndex(
                name: "ix_article_events_article_guid",
                table: "article_events",
                column: "article_guid");

            migrationBuilder.CreateEventBaseRowTrigger("article_events");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropEventBaseRowTrigger("article_events");

            migrationBuilder.DropTable(
                name: "article_events");

            migrationBuilder.DropTable(
                name: "article_event_types");

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 47);

            migrationBuilder.DeleteData(
                table: "event_types",
                keyColumn: "id",
                keyValue: 1);
        }
    }
}
