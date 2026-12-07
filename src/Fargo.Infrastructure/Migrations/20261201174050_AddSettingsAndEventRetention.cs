using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSettingsAndEventRetention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "item_event_compactions",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    article_guid = table.Column<Guid>(type: "uuid", nullable: false),
                    compacted_through = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    compacted_event_count = table.Column<long>(type: "bigint", nullable: false),
                    retention_period = table.Column<long>(type: "bigint", nullable: false),
                    performed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_item_event_compactions", x => x.guid);
                    table.ForeignKey(
                        name: "fk_item_event_compactions_articles_article_guid",
                        column: x => x.article_guid,
                        principalTable: "articles",
                        principalColumn: "guid",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "setting_keys",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_setting_keys", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "settings",
                columns: table => new
                {
                    guid = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<short>(type: "smallint", nullable: false),
                    scope = table.Column<int>(type: "integer", nullable: true),
                    value = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by_actor_guid = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_settings", x => x.guid);
                    table.ForeignKey(
                        name: "fk_settings_event_types_scope",
                        column: x => x.scope,
                        principalTable: "event_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_settings_setting_keys_key",
                        column: x => x.key,
                        principalTable: "setting_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "action_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 57, "ReadSettings" },
                    { 58, "EditSettings" }
                });

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[] { 802, "SettingSet" });

            migrationBuilder.InsertData(
                table: "item_event_types",
                columns: new[] { "id", "name" },
                values: new object[] { (short)4, "OpeningBalance" });

            migrationBuilder.InsertData(
                table: "setting_keys",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "EventRetention" },
                    { (short)2, "AuditLogRetention" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_item_event_compactions_article_guid",
                table: "item_event_compactions",
                column: "article_guid",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_setting_keys_name",
                table: "setting_keys",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_settings_key_general",
                table: "settings",
                column: "key",
                unique: true,
                filter: "scope IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_settings_key_scope",
                table: "settings",
                columns: new[] { "key", "scope" },
                unique: true,
                filter: "scope IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_settings_scope",
                table: "settings",
                column: "scope");

            // The Administrators group and the admin user hold every action type, so the new ones are granted to them.
            // Other users and groups are granted nothing.
            migrationBuilder.Sql(@"
                INSERT INTO user_group_permissions (user_group_guid, action_type)
                SELECT g.guid, a.id
                FROM user_groups g
                CROSS JOIN action_types a
                WHERE g.guid = '00000000-0000-0000-0000-000000000003' AND a.id IN (57, 58)
                ON CONFLICT DO NOTHING;

                INSERT INTO actor_permissions (actor_guid, action_type)
                SELECT x.guid, a.id
                FROM actors x
                CROSS JOIN action_types a
                WHERE x.guid = '00000000-0000-0000-0000-000000000004' AND a.id IN (57, 58)
                ON CONFLICT DO NOTHING;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Removing the opening balances changes the stock of compacted articles: the events they replaced are gone.
            // Roll back only before retention has compacted anything.
            migrationBuilder.Sql(@"
                DELETE FROM user_group_permissions WHERE action_type IN (57, 58);
                DELETE FROM actor_permissions WHERE action_type IN (57, 58);
                DELETE FROM item_events WHERE item_event_type = 4;
            ");

            migrationBuilder.DropTable(
                name: "item_event_compactions");

            migrationBuilder.DropTable(
                name: "settings");

            migrationBuilder.DropTable(
                name: "setting_keys");

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 57);

            migrationBuilder.DeleteData(
                table: "action_types",
                keyColumn: "id",
                keyValue: 58);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 802);

            migrationBuilder.DeleteData(
                table: "item_event_types",
                keyColumn: "id",
                keyValue: (short)4);
        }
    }
}
