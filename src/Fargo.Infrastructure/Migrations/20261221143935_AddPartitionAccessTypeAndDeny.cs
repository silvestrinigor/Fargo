using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPartitionAccessTypeAndDeny : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_denied",
                table: "user_group_permissions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "access_type",
                table: "user_group_partition_accesses",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<bool>(
                name: "is_denied",
                table: "user_group_partition_accesses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_denied",
                table: "actor_permissions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "access_type",
                table: "actor_partition_accesses",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<bool>(
                name: "is_denied",
                table: "actor_partition_accesses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "partition_access_types",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_partition_access_types", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "partition_access_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { 1, "Read" },
                    { 2, "ReadAndWrite" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_user_group_partition_accesses_access_type",
                table: "user_group_partition_accesses",
                column: "access_type");

            migrationBuilder.CreateIndex(
                name: "ix_actor_partition_accesses_access_type",
                table: "actor_partition_accesses",
                column: "access_type");

            migrationBuilder.CreateIndex(
                name: "ix_partition_access_types_name",
                table: "partition_access_types",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_actor_partition_accesses_partition_access_types_access_type",
                table: "actor_partition_accesses",
                column: "access_type",
                principalTable: "partition_access_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_user_group_partition_accesses_partition_access_types_access",
                table: "user_group_partition_accesses",
                column: "access_type",
                principalTable: "partition_access_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_actor_partition_accesses_partition_access_types_access_type",
                table: "actor_partition_accesses");

            migrationBuilder.DropForeignKey(
                name: "fk_user_group_partition_accesses_partition_access_types_access",
                table: "user_group_partition_accesses");

            migrationBuilder.DropTable(
                name: "partition_access_types");

            migrationBuilder.DropIndex(
                name: "ix_user_group_partition_accesses_access_type",
                table: "user_group_partition_accesses");

            migrationBuilder.DropIndex(
                name: "ix_actor_partition_accesses_access_type",
                table: "actor_partition_accesses");

            migrationBuilder.DropColumn(
                name: "is_denied",
                table: "user_group_permissions");

            migrationBuilder.DropColumn(
                name: "access_type",
                table: "user_group_partition_accesses");

            migrationBuilder.DropColumn(
                name: "is_denied",
                table: "user_group_partition_accesses");

            migrationBuilder.DropColumn(
                name: "is_denied",
                table: "actor_permissions");

            migrationBuilder.DropColumn(
                name: "access_type",
                table: "actor_partition_accesses");

            migrationBuilder.DropColumn(
                name: "is_denied",
                table: "actor_partition_accesses");
        }
    }
}
