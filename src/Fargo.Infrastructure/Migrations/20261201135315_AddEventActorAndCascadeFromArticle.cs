using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEventActorAndCascadeFromArticle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_item_events_articles_article_guid",
                table: "item_events");

            migrationBuilder.AddColumn<Guid>(
                name: "actor_guid",
                table: "events",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000005"));

            migrationBuilder.CreateIndex(
                name: "ix_events_actor_guid_occurred_at",
                table: "events",
                columns: new[] { "actor_guid", "occurred_at" });

            migrationBuilder.AddForeignKey(
                name: "fk_item_events_articles_article_guid",
                table: "item_events",
                column: "article_guid",
                principalTable: "articles",
                principalColumn: "guid",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.CreateItemEventBaseRowTrigger();
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropItemEventBaseRowTrigger();

            migrationBuilder.DropForeignKey(
                name: "fk_item_events_articles_article_guid",
                table: "item_events");

            migrationBuilder.DropIndex(
                name: "ix_events_actor_guid_occurred_at",
                table: "events");

            migrationBuilder.DropColumn(
                name: "actor_guid",
                table: "events");

            migrationBuilder.AddForeignKey(
                name: "fk_item_events_articles_article_guid",
                table: "item_events",
                column: "article_guid",
                principalTable: "articles",
                principalColumn: "guid",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
