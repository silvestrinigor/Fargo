using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReshapeAuditLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<IPAddress>(
                name: "ip_address",
                table: "audit_logs",
                type: "inet",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_llm_request",
                table: "audit_logs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Audit logs written so far all came from HTTP requests (1).
            migrationBuilder.AddColumn<int>(
                name: "source_type",
                table: "audit_logs",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "audit_source_types",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_source_types", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "audit_source_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 1, "Http" },
                    { 2, "Integration" },
                    { 3, "System" }
                });

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 99, "Legacy" },
                    { 101, "ArticleCreate" },
                    { 102, "ArticleUpdate" },
                    { 103, "ArticleSetActive" },
                    { 104, "ArticleSetPartitions" },
                    { 105, "ArticleDelete" },
                    { 201, "ItemCreate" },
                    { 202, "ItemSetPartitions" },
                    { 203, "ItemSetLocation" },
                    { 204, "ItemRemoveFromContainer" },
                    { 205, "ItemDelete" },
                    { 206, "ItemEventCreate" },
                    { 301, "PartitionCreate" },
                    { 302, "PartitionUpdate" },
                    { 303, "PartitionSetParent" },
                    { 304, "PartitionDelete" },
                    { 401, "UserCreate" },
                    { 402, "UserUpdate" },
                    { 403, "UserSetActive" },
                    { 404, "UserSetPermissions" },
                    { 405, "UserSetUserGroups" },
                    { 406, "UserSetPartitions" },
                    { 407, "UserResetPassword" },
                    { 408, "UserSetPasswordExpiration" },
                    { 409, "UserRemovePasswordExpiration" },
                    { 410, "UserDelete" },
                    { 501, "UserGroupCreate" },
                    { 502, "UserGroupUpdate" },
                    { 503, "UserGroupSetActive" },
                    { 504, "UserGroupSetPermissions" },
                    { 505, "UserGroupSetPartitions" },
                    { 506, "UserGroupSetParent" },
                    { 507, "UserGroupRemoveParent" },
                    { 508, "UserGroupDelete" },
                    { 601, "ServiceAccountCreate" },
                    { 602, "ServiceAccountUpdate" },
                    { 603, "ServiceAccountSetActive" },
                    { 604, "ServiceAccountSetPermissions" },
                    { 605, "ServiceAccountSetPartitions" },
                    { 606, "ServiceAccountDelete" },
                    { 607, "ServiceAccountRotateSecret" },
                    { 701, "IdentityLogin" },
                    { 702, "IdentityLogout" },
                    { 703, "IdentityRefresh" },
                    { 704, "IdentityPasswordChange" },
                    { 705, "ServiceToken" },
                    { 801, "InitializeSystem" },
                    { 901, "SupplyOrderCreate" },
                    { 902, "SupplyOrderAddLine" },
                    { 903, "SupplyOrderChangeLineQuantity" },
                    { 904, "SupplyOrderRemoveLine" },
                    { 905, "SupplyOrderSetReceivingContainer" },
                    { 906, "SupplyOrderPlace" },
                    { 907, "SupplyOrderReceive" },
                    { 908, "SupplyOrderCancel" },
                    { 909, "SupplyOrderClose" }
                });

            // The audit log type used to be a coarse family, with the command in command_name. Move every row to
            // the type of its command; a command that no longer exists becomes Legacy (99). This runs before the
            // old types are deleted and the command_name column is dropped.
            migrationBuilder.Sql(@"
            UPDATE audit_logs SET audit_log_type = CASE command_name
                WHEN 'ArticleSetPartitionsCommand' THEN 104
                WHEN 'ServiceAccountUpdateCommand' THEN 602
                WHEN 'PartitionCreateCommand' THEN 301
                WHEN 'ItemDeleteCommand' THEN 205
                WHEN 'SupplyOrderCancelCommand' THEN 908
                WHEN 'ServiceTokenCommand' THEN 705
                WHEN 'SupplyOrderSetReceivingContainerCommand' THEN 905
                WHEN 'UserSetUserGroupsCommand' THEN 405
                WHEN 'UserGroupSetActiveCommand' THEN 503
                WHEN 'IdentityLoginCommand' THEN 701
                WHEN 'UserGroupCreateCommand' THEN 501
                WHEN 'SupplyOrderChangeLineQuantityCommand' THEN 903
                WHEN 'UserSetPasswordExpirationCommand' THEN 408
                WHEN 'ArticleDeleteCommand' THEN 105
                WHEN 'ArticleUpdateCommand' THEN 102
                WHEN 'ServiceAccountDeleteCommand' THEN 606
                WHEN 'UserGroupRemoveParentCommand' THEN 507
                WHEN 'UserCreateCommand' THEN 401
                WHEN 'ServiceAccountRotateSecretCommand' THEN 607
                WHEN 'UserRemovePasswordExpirationCommand' THEN 409
                WHEN 'SupplyOrderReceiveCommand' THEN 907
                WHEN 'UserSetPermissionsCommand' THEN 404
                WHEN 'UserDeleteCommand' THEN 410
                WHEN 'ServiceAccountSetActiveCommand' THEN 603
                WHEN 'SupplyOrderPlaceCommand' THEN 906
                WHEN 'UserResetPasswordCommand' THEN 407
                WHEN 'IdentityLogoutCommand' THEN 702
                WHEN 'ArticleSetActiveCommand' THEN 103
                WHEN 'IdentityPasswordChangeCommand' THEN 704
                WHEN 'UserSetPartitionsCommand' THEN 406
                WHEN 'ItemCreateCommand' THEN 201
                WHEN 'UserGroupSetParentCommand' THEN 506
                WHEN 'ServiceAccountCreateCommand' THEN 601
                WHEN 'UserGroupSetPermissionsCommand' THEN 504
                WHEN 'InitializeSystemCommand' THEN 801
                WHEN 'SupplyOrderCloseCommand' THEN 909
                WHEN 'ServiceAccountSetPartitionsCommand' THEN 605
                WHEN 'PartitionSetParentCommand' THEN 303
                WHEN 'SupplyOrderCreateCommand' THEN 901
                WHEN 'UserGroupSetPartitionsCommand' THEN 505
                WHEN 'ItemSetLocationCommand' THEN 203
                WHEN 'ItemEventCreateCommand' THEN 206
                WHEN 'SupplyOrderAddLineCommand' THEN 902
                WHEN 'ItemSetPartitionsCommand' THEN 202
                WHEN 'PartitionDeleteCommand' THEN 304
                WHEN 'ServiceAccountSetPermissionsCommand' THEN 604
                WHEN 'ArticleCreateCommand' THEN 101
                WHEN 'UserUpdateCommand' THEN 402
                WHEN 'UserSetActiveCommand' THEN 403
                WHEN 'PartitionUpdateCommand' THEN 302
                WHEN 'ItemRemoveFromContainerCommand' THEN 204
                WHEN 'SupplyOrderRemoveLineCommand' THEN 904
                WHEN 'IdentityRefreshCommand' THEN 703
                WHEN 'UserGroupDeleteCommand' THEN 508
                WHEN 'UserGroupUpdateCommand' THEN 502
                ELSE 99
            END;");

            migrationBuilder.DropForeignKey(
                name: "fk_audit_logs_actor_types_actor_type",
                table: "audit_logs");

            migrationBuilder.DropIndex(
                name: "ix_audit_logs_actor_type",
                table: "audit_logs");

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 16);

            migrationBuilder.DropColumn(
                name: "actor_type",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "command_name",
                table: "audit_logs");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_source_type",
                table: "audit_logs",
                column: "source_type");

            migrationBuilder.CreateIndex(
                name: "ix_audit_source_types_name",
                table: "audit_source_types",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_audit_logs_audit_source_types_source_type",
                table: "audit_logs",
                column: "source_type",
                principalTable: "audit_source_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_audit_logs_audit_source_types_source_type",
                table: "audit_logs");

            migrationBuilder.DropIndex(
                name: "ix_audit_logs_source_type",
                table: "audit_logs");

            migrationBuilder.AddColumn<byte>(
                name: "actor_type",
                table: "audit_logs",
                type: "smallint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.AddColumn<string>(
                name: "command_name",
                table: "audit_logs",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.InsertData(
                table: "audit_log_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 1, "EntityCreated" },
                    { 2, "EntityUpdated" },
                    { 3, "EntityDeleted" },
                    { 4, "ItemEventRecorded" },
                    { 5, "Authenticated" },
                    { 6, "LoggedOut" },
                    { 7, "TokenRefreshed" },
                    { 8, "ServiceTokenIssued" },
                    { 9, "PasswordChanged" },
                    { 10, "ServiceAccountSecretRotated" },
                    { 11, "SystemInitialized" },
                    { 12, "SupplyOrderPlaced" },
                    { 13, "SupplyOrderReceived" },
                    { 14, "SupplyOrderCancelled" },
                    { 15, "SupplyOrderClosed" },
                    { 16, "PermissionsChanged" }
                });

            // Restore the coarse family and the command name, and take the actor type from the actor.
            migrationBuilder.Sql(@"
            UPDATE audit_logs
            SET command_name = CASE WHEN audit_log_type = 99 THEN 'Legacy' ELSE t.name || 'Command' END
            FROM audit_log_types AS t
            WHERE t.id = audit_logs.audit_log_type;");

            migrationBuilder.Sql(@"
            UPDATE audit_logs SET audit_log_type = CASE audit_log_type
                WHEN 104 THEN 2
                WHEN 602 THEN 2
                WHEN 301 THEN 1
                WHEN 205 THEN 3
                WHEN 908 THEN 14
                WHEN 705 THEN 8
                WHEN 905 THEN 2
                WHEN 405 THEN 2
                WHEN 503 THEN 2
                WHEN 701 THEN 5
                WHEN 501 THEN 1
                WHEN 903 THEN 2
                WHEN 408 THEN 2
                WHEN 105 THEN 3
                WHEN 102 THEN 2
                WHEN 606 THEN 3
                WHEN 507 THEN 2
                WHEN 401 THEN 1
                WHEN 607 THEN 10
                WHEN 409 THEN 2
                WHEN 907 THEN 13
                WHEN 404 THEN 16
                WHEN 410 THEN 3
                WHEN 603 THEN 2
                WHEN 906 THEN 12
                WHEN 407 THEN 9
                WHEN 702 THEN 6
                WHEN 103 THEN 2
                WHEN 704 THEN 9
                WHEN 406 THEN 2
                WHEN 201 THEN 1
                WHEN 506 THEN 2
                WHEN 601 THEN 1
                WHEN 504 THEN 16
                WHEN 801 THEN 11
                WHEN 909 THEN 15
                WHEN 605 THEN 2
                WHEN 303 THEN 2
                WHEN 901 THEN 1
                WHEN 505 THEN 2
                WHEN 203 THEN 2
                WHEN 206 THEN 4
                WHEN 902 THEN 2
                WHEN 202 THEN 2
                WHEN 304 THEN 3
                WHEN 604 THEN 16
                WHEN 101 THEN 1
                WHEN 402 THEN 2
                WHEN 403 THEN 2
                WHEN 302 THEN 2
                WHEN 204 THEN 2
                WHEN 904 THEN 2
                WHEN 703 THEN 7
                WHEN 508 THEN 3
                WHEN 502 THEN 2
                ELSE 1
            END;");

            migrationBuilder.Sql(@"
            UPDATE audit_logs SET actor_type = a.actor_type
            FROM actors AS a
            WHERE a.guid = audit_logs.actor_guid;");

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 99);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 101);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 102);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 103);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 104);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 105);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 201);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 202);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 203);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 204);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 205);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 206);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 301);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 302);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 303);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 304);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 401);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 402);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 403);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 404);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 405);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 406);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 407);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 408);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 409);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 410);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 501);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 502);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 503);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 504);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 505);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 506);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 507);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 508);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 601);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 602);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 603);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 604);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 605);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 606);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 607);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 701);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 702);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 703);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 704);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 705);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 801);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 901);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 902);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 903);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 904);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 905);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 906);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 907);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 908);

            migrationBuilder.DeleteData(
                table: "audit_log_types",
                keyColumn: "id",
                keyValue: 909);

            migrationBuilder.DropTable(
                name: "audit_source_types");

            migrationBuilder.DropColumn(
                name: "ip_address",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "is_llm_request",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "source_type",
                table: "audit_logs");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_actor_type",
                table: "audit_logs",
                column: "actor_type");

            migrationBuilder.AddForeignKey(
                name: "fk_audit_logs_actor_types_actor_type",
                table: "audit_logs",
                column: "actor_type",
                principalTable: "actor_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}