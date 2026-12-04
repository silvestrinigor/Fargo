using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ArticleExternalId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "article_barcodes");

            migrationBuilder.AddColumn<string>(
                name: "external_id",
                table: "articles",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_articles_external_id",
                table: "articles",
                column: "external_id",
                unique: true,
                filter: "external_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_articles_external_id",
                table: "articles");

            migrationBuilder.DropColumn(
                name: "external_id",
                table: "articles");

            migrationBuilder.CreateTable(
                name: "article_barcodes",
                columns: table => new
                {
                    article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    ean13 = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_article_barcodes", x => x.article_guid);
                    table.ForeignKey(
                        name: "fk_article_barcodes_articles_article_guid",
                        column: x => x.article_guid,
                        principalTable: "articles",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_article_barcodes_ean13",
                table: "article_barcodes",
                column: "ean13",
                unique: true,
                filter: "ean13 IS NOT NULL");
        }
    }
}
