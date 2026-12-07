using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOutboxActorGuid : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "actor_guid",
                table: "outbox_messages",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000005"));

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_actor_guid",
                table: "outbox_messages",
                column: "actor_guid");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_outbox_messages_actor_guid",
                table: "outbox_messages");

            migrationBuilder.DropColumn(
                name: "actor_guid",
                table: "outbox_messages");
        }
    }
}
