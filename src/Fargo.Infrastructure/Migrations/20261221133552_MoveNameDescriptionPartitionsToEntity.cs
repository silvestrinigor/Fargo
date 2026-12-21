using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MoveNameDescriptionPartitionsToEntity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Add the new shared columns and table before moving any data into them.
            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "entities",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "name",
                table: "entities",
                type: "citext",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "entity_partitions",
                columns: table => new
                {
                    entity_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    partition_guid = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_entity_partitions", x => new { x.entity_guid, x.partition_guid });
                    table.ForeignKey(
                        name: "fk_entity_partitions_entities_entity_guid",
                        column: x => x.entity_guid,
                        principalTable: "entities",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_entity_partitions_partitions_partition_guid",
                        column: x => x.partition_guid,
                        principalTable: "partitions",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_entities_name",
                table: "entities",
                column: "name");

            migrationBuilder.CreateIndex(
                name: "ix_actors_actor_type",
                table: "actors",
                column: "actor_type");

            migrationBuilder.CreateIndex(
                name: "ix_entity_partitions_partition_guid",
                table: "entity_partitions",
                column: "partition_guid");

            // 2. Move the name and description of every kind onto the shared entities row. Actors and user groups
            //    keep their nameid as the entity name; a supply order keeps its reference.
            migrationBuilder.Sql("UPDATE entities e SET name = a.name, description = a.description FROM articles a WHERE a.guid = e.guid;");
            migrationBuilder.Sql("UPDATE entities e SET name = i.name, description = i.description FROM items i WHERE i.guid = e.guid;");
            migrationBuilder.Sql("UPDATE entities e SET name = p.name, description = p.description FROM partitions p WHERE p.guid = e.guid;");
            migrationBuilder.Sql("UPDATE entities e SET name = ac.nameid, description = ac.description FROM actors ac WHERE ac.guid = e.guid;");
            migrationBuilder.Sql("UPDATE entities e SET name = ug.nameid, description = ug.description FROM user_groups ug WHERE ug.guid = e.guid;");
            migrationBuilder.Sql("UPDATE entities e SET name = so.reference, description = so.description FROM supply_orders so WHERE so.guid = e.guid;");

            // 3. Merge the per-kind partition membership tables into the single entity_partitions table.
            migrationBuilder.Sql(
                """
                INSERT INTO entity_partitions (entity_guid, partition_guid)
                SELECT article_guid, partition_guid FROM article_partitions
                UNION
                SELECT item_guid, partition_guid FROM item_partitions
                UNION
                SELECT actor_guid, partition_guid FROM actor_partitions
                UNION
                SELECT user_group_guid, partition_guid FROM user_group_partitions
                UNION
                SELECT supply_order_guid, partition_guid FROM supply_order_partitions;
                """);

            // 4. Drop the now-redundant per-kind columns, indexes and tables.
            migrationBuilder.DropIndex(name: "ix_user_groups_nameid", table: "user_groups");
            migrationBuilder.DropIndex(name: "ix_actors_actor_type_nameid", table: "actors");

            migrationBuilder.DropColumn(name: "description", table: "user_groups");
            migrationBuilder.DropColumn(name: "nameid", table: "user_groups");
            migrationBuilder.DropColumn(name: "description", table: "supply_orders");
            migrationBuilder.DropColumn(name: "reference", table: "supply_orders");
            migrationBuilder.DropColumn(name: "description", table: "partitions");
            migrationBuilder.DropColumn(name: "name", table: "partitions");
            migrationBuilder.DropColumn(name: "description", table: "items");
            migrationBuilder.DropColumn(name: "name", table: "items");
            migrationBuilder.DropColumn(name: "description", table: "articles");
            migrationBuilder.DropColumn(name: "name", table: "articles");
            migrationBuilder.DropColumn(name: "description", table: "actors");
            migrationBuilder.DropColumn(name: "nameid", table: "actors");

            migrationBuilder.DropTable(name: "actor_partitions");
            migrationBuilder.DropTable(name: "article_partitions");
            migrationBuilder.DropTable(name: "item_partitions");
            migrationBuilder.DropTable(name: "supply_order_partitions");
            migrationBuilder.DropTable(name: "user_group_partitions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 1. Re-add the per-kind columns (nullable or defaulted) so data can be moved back.
            migrationBuilder.AddColumn<string>(
                name: "description", table: "user_groups", type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "nameid", table: "user_groups", type: "citext", maxLength: 100, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "description", table: "supply_orders", type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "reference", table: "supply_orders", type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "description", table: "partitions", type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "name", table: "partitions", type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "description", table: "items", type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "name", table: "items", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(
                name: "description", table: "articles", type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "name", table: "articles", type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "description", table: "actors", type: "character varying(500)", maxLength: 500, nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(
                name: "nameid", table: "actors", type: "citext", maxLength: 100, nullable: false, defaultValue: "");

            migrationBuilder.CreateTable(
                name: "actor_partitions",
                columns: table => new
                {
                    actor_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    partition_guid = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_actor_partitions", x => new { x.actor_guid, x.partition_guid });
                    table.ForeignKey(
                        name: "fk_actor_partitions_actors_actor_guid",
                        column: x => x.actor_guid, principalTable: "actors", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_actor_partitions_partitions_partition_guid",
                        column: x => x.partition_guid, principalTable: "partitions", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "article_partitions",
                columns: table => new
                {
                    article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    partition_guid = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_article_partitions", x => new { x.article_guid, x.partition_guid });
                    table.ForeignKey(
                        name: "fk_article_partitions_articles_article_guid",
                        column: x => x.article_guid, principalTable: "articles", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_article_partitions_partitions_partition_guid",
                        column: x => x.partition_guid, principalTable: "partitions", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "item_partitions",
                columns: table => new
                {
                    item_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    partition_guid = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_item_partitions", x => new { x.item_guid, x.partition_guid });
                    table.ForeignKey(
                        name: "fk_item_partitions_items_item_guid",
                        column: x => x.item_guid, principalTable: "items", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_item_partitions_partitions_partition_guid",
                        column: x => x.partition_guid, principalTable: "partitions", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "supply_order_partitions",
                columns: table => new
                {
                    supply_order_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    partition_guid = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_supply_order_partitions", x => new { x.supply_order_guid, x.partition_guid });
                    table.ForeignKey(
                        name: "fk_supply_order_partitions_partitions_partition_guid",
                        column: x => x.partition_guid, principalTable: "partitions", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_supply_order_partitions_supply_orders_supply_order_guid",
                        column: x => x.supply_order_guid, principalTable: "supply_orders", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_group_partitions",
                columns: table => new
                {
                    user_group_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    partition_guid = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_group_partitions", x => new { x.user_group_guid, x.partition_guid });
                    table.ForeignKey(
                        name: "fk_user_group_partitions_partitions_partition_guid",
                        column: x => x.partition_guid, principalTable: "partitions", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_group_partitions_user_groups_user_group_guid",
                        column: x => x.user_group_guid, principalTable: "user_groups", principalColumn: "guid", onDelete: ReferentialAction.Cascade);
                });

            // 2. Move the name/description back onto each kind, and split the membership rows back per kind.
            migrationBuilder.Sql("UPDATE articles a SET name = e.name, description = e.description FROM entities e WHERE e.guid = a.guid;");
            migrationBuilder.Sql("UPDATE items i SET name = e.name, description = e.description FROM entities e WHERE e.guid = i.guid;");
            migrationBuilder.Sql("UPDATE partitions p SET name = e.name, description = e.description FROM entities e WHERE e.guid = p.guid;");
            migrationBuilder.Sql("UPDATE actors ac SET nameid = e.name, description = e.description FROM entities e WHERE e.guid = ac.guid;");
            migrationBuilder.Sql("UPDATE user_groups ug SET nameid = e.name, description = e.description FROM entities e WHERE e.guid = ug.guid;");
            migrationBuilder.Sql("UPDATE supply_orders so SET reference = e.name, description = e.description FROM entities e WHERE e.guid = so.guid;");

            migrationBuilder.Sql("INSERT INTO article_partitions (article_guid, partition_guid) SELECT ep.entity_guid, ep.partition_guid FROM entity_partitions ep JOIN articles a ON a.guid = ep.entity_guid;");
            migrationBuilder.Sql("INSERT INTO item_partitions (item_guid, partition_guid) SELECT ep.entity_guid, ep.partition_guid FROM entity_partitions ep JOIN items i ON i.guid = ep.entity_guid;");
            migrationBuilder.Sql("INSERT INTO actor_partitions (actor_guid, partition_guid) SELECT ep.entity_guid, ep.partition_guid FROM entity_partitions ep JOIN actors ac ON ac.guid = ep.entity_guid;");
            migrationBuilder.Sql("INSERT INTO user_group_partitions (user_group_guid, partition_guid) SELECT ep.entity_guid, ep.partition_guid FROM entity_partitions ep JOIN user_groups ug ON ug.guid = ep.entity_guid;");
            migrationBuilder.Sql("INSERT INTO supply_order_partitions (supply_order_guid, partition_guid) SELECT ep.entity_guid, ep.partition_guid FROM entity_partitions ep JOIN supply_orders so ON so.guid = ep.entity_guid;");

            // 3. Drop the shared table, columns and indexes.
            migrationBuilder.DropTable(name: "entity_partitions");

            migrationBuilder.DropIndex(name: "ix_entities_name", table: "entities");
            migrationBuilder.DropIndex(name: "ix_actors_actor_type", table: "actors");

            migrationBuilder.DropColumn(name: "description", table: "entities");
            migrationBuilder.DropColumn(name: "name", table: "entities");

            migrationBuilder.CreateIndex(
                name: "ix_user_groups_nameid", table: "user_groups", column: "nameid", unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_actors_actor_type_nameid", table: "actors", columns: new[] { "actor_type", "nameid" }, unique: true);

            migrationBuilder.CreateIndex(name: "ix_actor_partitions_partition_guid", table: "actor_partitions", column: "partition_guid");
            migrationBuilder.CreateIndex(name: "ix_article_partitions_partition_guid", table: "article_partitions", column: "partition_guid");
            migrationBuilder.CreateIndex(name: "ix_item_partitions_partition_guid", table: "item_partitions", column: "partition_guid");
            migrationBuilder.CreateIndex(name: "ix_supply_order_partitions_partition_guid", table: "supply_order_partitions", column: "partition_guid");
            migrationBuilder.CreateIndex(name: "ix_user_group_partitions_partition_guid", table: "user_group_partitions", column: "partition_guid");
        }
    }
}
