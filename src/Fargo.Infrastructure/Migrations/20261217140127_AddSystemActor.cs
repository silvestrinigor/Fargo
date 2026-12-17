using Fargo.Core.Common;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemActor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "actor_types",
                columns: new[] { "id", "name" },
                values: new object[] { (byte)3, "System" });

            // The System actor is a real actor row. Actors use table-per-type, so it needs its base entity row and its
            // actor row. It has no satellite, no partitions and no permissions.
            migrationBuilder.InsertData(
                table: "entities",
                columns: new[] { "guid", "entity_type" },
                values: new object[] { FargoCoreWellKnowGuids.SystemActorGuid, 2 });

            migrationBuilder.InsertData(
                table: "actors",
                columns: new[] { "guid", "actor_type", "description", "is_active", "nameid" },
                values: new object[] { FargoCoreWellKnowGuids.SystemActorGuid, (byte)3, "", true, "system" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "actors",
                keyColumn: "guid",
                keyValue: FargoCoreWellKnowGuids.SystemActorGuid);

            migrationBuilder.DeleteData(
                table: "entities",
                keyColumn: "guid",
                keyValue: FargoCoreWellKnowGuids.SystemActorGuid);

            migrationBuilder.DeleteData(
                table: "actor_types",
                keyColumn: "id",
                keyValue: (byte)3);
        }
    }
}
