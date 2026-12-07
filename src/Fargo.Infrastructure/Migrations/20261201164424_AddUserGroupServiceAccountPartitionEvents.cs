using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserGroupServiceAccountPartitionEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "partition_event_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_partition_event_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "service_account_event_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_service_account_event_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_event_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_event_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_group_event_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_group_event_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "partition_events",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    partition_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    partition_event_type = table.Column<short>(type: "smallint", nullable: false),
                    changed_fields = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_partition_events", x => x.guid);
                    table.ForeignKey(
                        name: "fk_partition_events_events_guid",
                        column: x => x.guid,
                        principalTable: "events",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_partition_events_partition_event_types_partition_event_type",
                        column: x => x.partition_event_type,
                        principalTable: "partition_event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_partition_events_partitions_partition_guid",
                        column: x => x.partition_guid,
                        principalTable: "partitions",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "service_account_events",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    service_account_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    service_account_event_type = table.Column<short>(type: "smallint", nullable: false),
                    changed_fields = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_account_events", x => x.guid);
                    table.ForeignKey(
                        name: "fk_service_account_events_actors_service_account_guid",
                        column: x => x.service_account_guid,
                        principalTable: "actors",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_service_account_events_events_guid",
                        column: x => x.guid,
                        principalTable: "events",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_service_account_events_service_account_event_types_service_",
                        column: x => x.service_account_event_type,
                        principalTable: "service_account_event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_events",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    user_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    user_event_type = table.Column<short>(type: "smallint", nullable: false),
                    changed_fields = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_events", x => x.guid);
                    table.ForeignKey(
                        name: "fk_user_events_actors_user_guid",
                        column: x => x.user_guid,
                        principalTable: "actors",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_events_events_guid",
                        column: x => x.guid,
                        principalTable: "events",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_events_user_event_types_user_event_type",
                        column: x => x.user_event_type,
                        principalTable: "user_event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_group_events",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    user_group_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    user_group_event_type = table.Column<short>(type: "smallint", nullable: false),
                    changed_fields = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_group_events", x => x.guid);
                    table.ForeignKey(
                        name: "fk_user_group_events_events_guid",
                        column: x => x.guid,
                        principalTable: "events",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_group_events_user_group_event_types_user_group_event_t",
                        column: x => x.user_group_event_type,
                        principalTable: "user_group_event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_user_group_events_user_groups_user_group_guid",
                        column: x => x.user_group_guid,
                        principalTable: "user_groups",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 48, "ReadArticle" },
                    { 49, "ReadItem" },
                    { 50, "ReadUser" },
                    { 51, "ReadUserGroup" },
                    { 52, "ReadPartition" },
                    { 53, "ReadUserEvents" },
                    { 54, "ReadUserGroupEvents" },
                    { 55, "ReadServiceAccountEvents" },
                    { 56, "ReadPartitionEvents" }
                });

            migrationBuilder.InsertData(
                table: "event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 2, "User" },
                    { 3, "UserGroup" },
                    { 4, "ServiceAccount" },
                    { 5, "Partition" }
                });

            migrationBuilder.InsertData(
                table: "partition_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Created" },
                    { (short)2, "Edited" },
                    { (short)3, "ParentChanged" }
                });

            migrationBuilder.InsertData(
                table: "service_account_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Created" },
                    { (short)2, "Edited" },
                    { (short)3, "Activated" },
                    { (short)4, "Deactivated" },
                    { (short)5, "PermissionsChanged" },
                    { (short)6, "PartitionsChanged" },
                    { (short)7, "SecretRotated" }
                });

            migrationBuilder.InsertData(
                table: "user_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Created" },
                    { (short)2, "Edited" },
                    { (short)3, "Activated" },
                    { (short)4, "Deactivated" },
                    { (short)5, "PermissionsChanged" },
                    { (short)6, "UserGroupsChanged" },
                    { (short)7, "PartitionsChanged" },
                    { (short)8, "PasswordReset" },
                    { (short)9, "PasswordExpirationChanged" }
                });

            migrationBuilder.InsertData(
                table: "user_group_event_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Created" },
                    { (short)2, "Edited" },
                    { (short)3, "Activated" },
                    { (short)4, "Deactivated" },
                    { (short)5, "PermissionsChanged" },
                    { (short)6, "PartitionsChanged" },
                    { (short)7, "ParentChanged" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_partition_event_types_name",
                table: "partition_event_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_partition_events_partition_event_type",
                table: "partition_events",
                column: "partition_event_type");

            migrationBuilder.CreateIndex(
                name: "ix_partition_events_partition_guid",
                table: "partition_events",
                column: "partition_guid");

            migrationBuilder.CreateIndex(
                name: "ix_service_account_event_types_name",
                table: "service_account_event_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_service_account_events_service_account_event_type",
                table: "service_account_events",
                column: "service_account_event_type");

            migrationBuilder.CreateIndex(
                name: "ix_service_account_events_service_account_guid",
                table: "service_account_events",
                column: "service_account_guid");

            migrationBuilder.CreateIndex(
                name: "ix_user_event_types_name",
                table: "user_event_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_events_user_event_type",
                table: "user_events",
                column: "user_event_type");

            migrationBuilder.CreateIndex(
                name: "ix_user_events_user_guid",
                table: "user_events",
                column: "user_guid");

            migrationBuilder.CreateIndex(
                name: "ix_user_group_event_types_name",
                table: "user_group_event_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_group_events_user_group_event_type",
                table: "user_group_events",
                column: "user_group_event_type");

            migrationBuilder.CreateIndex(
                name: "ix_user_group_events_user_group_guid",
                table: "user_group_events",
                column: "user_group_guid");

            migrationBuilder.CreateEventBaseRowTrigger("user_events");
            migrationBuilder.CreateEventBaseRowTrigger("user_group_events");
            migrationBuilder.CreateEventBaseRowTrigger("service_account_events");
            migrationBuilder.CreateEventBaseRowTrigger("partition_events");

            // The Administrators group and the admin user hold every action type, so the new ones are
            // granted to them. Other users and groups are granted nothing on purpose.
            migrationBuilder.Sql(@"
                INSERT INTO user_group_permissions (user_group_guid, action_type)
                SELECT g.guid, a.id
                FROM user_groups g
                CROSS JOIN action_types a
                WHERE g.guid = '00000000-0000-0000-0000-000000000003' AND a.id BETWEEN 46 AND 56
                ON CONFLICT DO NOTHING;

                INSERT INTO actor_permissions (actor_guid, action_type)
                SELECT x.guid, a.id
                FROM actors x
                CROSS JOIN action_types a
                WHERE x.guid = '00000000-0000-0000-0000-000000000004' AND a.id BETWEEN 46 AND 56
                ON CONFLICT DO NOTHING;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DELETE FROM user_group_permissions WHERE action_type BETWEEN 48 AND 56;
                DELETE FROM actor_permissions WHERE action_type BETWEEN 48 AND 56;
            ");

            migrationBuilder.DropEventBaseRowTrigger("user_events");
            migrationBuilder.DropEventBaseRowTrigger("user_group_events");
            migrationBuilder.DropEventBaseRowTrigger("service_account_events");
            migrationBuilder.DropEventBaseRowTrigger("partition_events");

            migrationBuilder.DropTable(
                name: "partition_events");

            migrationBuilder.DropTable(
                name: "service_account_events");

            migrationBuilder.DropTable(
                name: "user_events");

            migrationBuilder.DropTable(
                name: "user_group_events");

            migrationBuilder.DropTable(
                name: "partition_event_types");

            migrationBuilder.DropTable(
                name: "service_account_event_types");

            migrationBuilder.DropTable(
                name: "user_event_types");

            migrationBuilder.DropTable(
                name: "user_group_event_types");

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 48);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 49);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 50);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 51);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 52);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 53);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 54);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 55);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 56);

            migrationBuilder.DeleteData(
                table: "event_types",
                keyColumn: "id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "event_types",
                keyColumn: "id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "event_types",
                keyColumn: "id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "event_types",
                keyColumn: "id",
                keyValue: 5);
        }
    }
}
