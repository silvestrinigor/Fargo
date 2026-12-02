using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ContainerCapacityEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "last_reported_band",
                table: "item_container_metrics",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.CreateTable(
                name: "capacity_bands",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_capacity_bands", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "container_event_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_container_event_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "container_events",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    container_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    container_event_type = table.Column<short>(type: "smallint", nullable: false),
                    previous_band = table.Column<short>(type: "smallint", nullable: false),
                    new_band = table.Column<short>(type: "smallint", nullable: false),
                    max_mass_in_grams = table.Column<double>(type: "double precision", nullable: true, computedColumnSql: "CASE max_mass_unit WHEN 1 THEN max_mass_value * 0.001 WHEN 2 THEN max_mass_value * 1 WHEN 3 THEN max_mass_value * 1000 WHEN 4 THEN max_mass_value * 1000000 WHEN 5 THEN max_mass_value * 28.349523125 WHEN 6 THEN max_mass_value * 453.59237 END", stored: true),
                    used_mass_in_grams = table.Column<double>(type: "double precision", nullable: true, computedColumnSql: "CASE used_mass_unit WHEN 1 THEN used_mass_value * 0.001 WHEN 2 THEN used_mass_value * 1 WHEN 3 THEN used_mass_value * 1000 WHEN 4 THEN used_mass_value * 1000000 WHEN 5 THEN used_mass_value * 28.349523125 WHEN 6 THEN used_mass_value * 453.59237 END", stored: true),
                    max_mass_unit = table.Column<short>(type: "smallint", nullable: true),
                    max_mass_value = table.Column<double>(type: "double precision", nullable: true),
                    used_mass_unit = table.Column<short>(type: "smallint", nullable: true),
                    used_mass_value = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_container_events", x => x.guid);
                    table.CheckConstraint("ck_container_events_max_mass_value_and_unit", "(max_mass_value IS NULL) = (max_mass_unit IS NULL)");
                    table.CheckConstraint("ck_container_events_used_mass_value_and_unit", "(used_mass_value IS NULL) = (used_mass_unit IS NULL)");
                    table.ForeignKey(
                        name: "fk_container_events_capacity_bands_new_band",
                        column: x => x.new_band,
                        principalTable: "capacity_bands",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_container_events_capacity_bands_previous_band",
                        column: x => x.previous_band,
                        principalTable: "capacity_bands",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_container_events_container_event_types_container_event_type",
                        column: x => x.container_event_type,
                        principalTable: "container_event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_container_events_events_guid",
                        column: x => x.guid,
                        principalTable: "events",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_container_events_items_container_guid",
                        column: x => x.container_guid,
                        principalTable: "items",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_container_events_unit_mass_types_max_mass_unit",
                        column: x => x.max_mass_unit,
                        principalTable: "unit_mass_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_container_events_unit_mass_types_used_mass_unit",
                        column: x => x.used_mass_unit,
                        principalTable: "unit_mass_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[] { 59, "ReadContainerEvents" });

            migrationBuilder.InsertData(
                table: "capacity_bands",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)0, "None" },
                    { (short)1, "Half" },
                    { (short)2, "High" },
                    { (short)3, "Critical" },
                    { (short)4, "Reached" },
                    { (short)5, "Exceeded" }
                });

            migrationBuilder.InsertData(
                table: "container_event_types",
                columns: new[] { "id", "name" },
                values: new object[] { (short)1, "CapacityChanged" });

            migrationBuilder.InsertData(
                table: "event_types",
                columns: new[] { "id", "name" },
                values: new object[] { 6, "Container" });

            migrationBuilder.CreateIndex(
                name: "ix_item_container_metrics_last_reported_band",
                table: "item_container_metrics",
                column: "last_reported_band");

            migrationBuilder.CreateIndex(
                name: "ix_capacity_bands_name",
                table: "capacity_bands",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_container_event_types_name",
                table: "container_event_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_container_events_container_event_type",
                table: "container_events",
                column: "container_event_type");

            migrationBuilder.CreateIndex(
                name: "ix_container_events_container_guid",
                table: "container_events",
                column: "container_guid");

            migrationBuilder.CreateIndex(
                name: "ix_container_events_max_mass_unit",
                table: "container_events",
                column: "max_mass_unit");

            migrationBuilder.CreateIndex(
                name: "ix_container_events_new_band",
                table: "container_events",
                column: "new_band");

            migrationBuilder.CreateIndex(
                name: "ix_container_events_previous_band",
                table: "container_events",
                column: "previous_band");

            migrationBuilder.CreateIndex(
                name: "ix_container_events_used_mass_unit",
                table: "container_events",
                column: "used_mass_unit");

            migrationBuilder.AddForeignKey(
                name: "fk_item_container_metrics_capacity_bands_last_reported_band",
                table: "item_container_metrics",
                column: "last_reported_band",
                principalTable: "capacity_bands",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.CreateEventBaseRowTrigger("container_events");

            migrationBuilder.CreateContainerMaxMassTrigger();

            // The administrators may read the new events, like the other event permissions.
            migrationBuilder.Sql(@"
                INSERT INTO user_group_permissions (user_group_guid, action_type)
                SELECT g.guid, 59
                FROM user_groups g
                WHERE g.guid = '00000000-0000-0000-0000-000000000003'
                ON CONFLICT DO NOTHING;

                INSERT INTO actor_permissions (actor_guid, action_type)
                SELECT x.guid, 59
                FROM actors x
                WHERE x.guid = '00000000-0000-0000-0000-000000000004'
                ON CONFLICT DO NOTHING;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DELETE FROM user_group_permissions WHERE action_type = 59;
                DELETE FROM actor_permissions WHERE action_type = 59;
            ");

            migrationBuilder.DropContainerMaxMassTrigger();

            migrationBuilder.DropEventBaseRowTrigger("container_events");

            migrationBuilder.DropForeignKey(
                name: "fk_item_container_metrics_capacity_bands_last_reported_band",
                table: "item_container_metrics");

            migrationBuilder.DropTable(
                name: "container_events");

            migrationBuilder.DropTable(
                name: "capacity_bands");

            migrationBuilder.DropTable(
                name: "container_event_types");

            migrationBuilder.DropIndex(
                name: "ix_item_container_metrics_last_reported_band",
                table: "item_container_metrics");

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 59);

            migrationBuilder.DeleteData(
                table: "event_types",
                keyColumn: "id",
                keyValue: 6);

            migrationBuilder.DropColumn(
                name: "last_reported_band",
                table: "item_container_metrics");
        }
    }
}
