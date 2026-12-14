using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAssemblyEntity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "assemblies");

            migrationBuilder.DropIndex(
                name: "ix_article_item_events_operation_guid",
                table: "article_item_events");

            migrationBuilder.DropColumn(
                name: "operation_guid",
                table: "article_item_events");

            migrationBuilder.InsertData(
                table: "article_item_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)10, "Assembled" },
                    { (short)11, "Disassembled" }
                });

            migrationBuilder.UpdateData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 106,
                column: "name",
                value: "ItemAssemble");

            migrationBuilder.UpdateData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 107,
                column: "name",
                value: "ItemDisassemble");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)10);

            migrationBuilder.DeleteData(
                table: "article_item_event_types",
                keyColumn: "id",
                keyValue: (short)11);

            migrationBuilder.AddColumn<Guid>(
                name: "operation_guid",
                table: "article_item_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "assemblies",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    destination_container_guid = table.Column<Guid>(type: "uuid", nullable: true),
                    direction = table.Column<short>(type: "smallint", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    quantity = table.Column<double>(type: "double precision", nullable: false),
                    source_container_guid = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assemblies", x => x.guid);
                    table.ForeignKey(
                        name: "fk_assemblies_articles_article_guid",
                        column: x => x.article_guid,
                        principalTable: "articles",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 106,
                column: "name",
                value: "ArticleAssemble");

            migrationBuilder.UpdateData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 107,
                column: "name",
                value: "ArticleDisassemble");

            migrationBuilder.CreateIndex(
                name: "ix_article_item_events_operation_guid",
                table: "article_item_events",
                column: "operation_guid");

            migrationBuilder.CreateIndex(
                name: "ix_assemblies_article_guid",
                table: "assemblies",
                column: "article_guid");
        }
    }
}
