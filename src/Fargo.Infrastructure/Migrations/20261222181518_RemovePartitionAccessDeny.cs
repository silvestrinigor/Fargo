using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemovePartitionAccessDeny : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Partition access is now grant-only. A deny row granted nothing, so dropping the column must not
            // leave it behind as a grant: delete every deny row first, then remove the column.
            migrationBuilder.Sql("DELETE FROM user_group_partition_accesses WHERE is_denied = true;");

            migrationBuilder.Sql("DELETE FROM actor_partition_accesses WHERE is_denied = true;");

            migrationBuilder.DropColumn(
                name: "is_denied",
                table: "user_group_partition_accesses");

            migrationBuilder.DropColumn(
                name: "is_denied",
                table: "actor_partition_accesses");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_denied",
                table: "user_group_partition_accesses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_denied",
                table: "actor_partition_accesses",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
